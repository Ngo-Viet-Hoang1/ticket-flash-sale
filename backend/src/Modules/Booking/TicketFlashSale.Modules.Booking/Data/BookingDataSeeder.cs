using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Npgsql;
using NpgsqlTypes;
using TicketFlashSale.Modules.Booking.Contracts;
using TicketFlashSale.Modules.Booking.Data.Entities;

namespace TicketFlashSale.Modules.Booking.Data;

internal readonly record struct SeedOrderRow(
    Guid Id,
    Guid UserId,
    Guid EventId,
    decimal TotalAmount,
    string Currency,
    string Status,
    DateTimeOffset ExpiresAt,
    DateTimeOffset CreatedAt);

internal readonly record struct SeedEventSeatRow(
    Guid Id,
    Guid EventId,
    Guid SectionId,
    Guid SeatId,
    Guid TicketTierId,
    string SectionName,
    string RowLabel,
    int SeatNumber,
    string TierName,
    decimal UnitPrice,
    string Status,
    Guid? OwnerUserId,
    DateTimeOffset? HeldUntil,
    Guid? CurrentOrderId,
    DateTimeOffset CreatedAt);

internal readonly record struct SeedOrderItemRow(
    Guid Id,
    Guid OrderId,
    Guid EventSeatId,
    string SectionName,
    string SeatLabel,
    string TierName,
    decimal UnitPrice,
    DateTimeOffset CreatedAt);

internal readonly record struct SeedTicketRow(
    Guid Id,
    Guid OrderId,
    Guid EventId,
    Guid EventSeatId,
    Guid UserId,
    string TicketCode,
    string QrPayload,
    string Status,
    DateTimeOffset? CheckedInAt,
    DateTimeOffset CreatedAt);

internal sealed record BookingSeedBatch(
    IReadOnlyList<SeedOrderRow> Orders,
    IReadOnlyList<SeedEventSeatRow> EventSeats,
    IReadOnlyList<SeedOrderItemRow> OrderItems,
    IReadOnlyList<SeedTicketRow> Tickets);

internal sealed class BookingDataSeeder(
    BookingDbContext db,
    TimeProvider timeProvider,
    ILogger<BookingDataSeeder> logger)
{
    public async Task SeedEventInventoryAsync(
        BookingEventSeedInputDto seedInput,
        CancellationToken ct = default)
    {
        if (await db.EventSaleWindows.AnyAsync(w => w.EventId == seedInput.EventId, ct))
        {
            if (logger.IsEnabled(LogLevel.Information))
            {
                logger.LogInformation(
                    "Booking module inventory for event {EventId} is already seeded. Skipping seeder.",
                    seedInput.EventId);
            }
            return;
        }

        await using var tx = await db.Database.BeginTransactionAsync(ct);

        EventSaleWindow saleWindow = new(
            seedInput.EventId,
            seedInput.Status,
            seedInput.SaleStartAt,
            seedInput.SaleEndAt,
            seedInput.EventDate,
            seedInput.Currency);

        db.EventSaleWindows.Add(saleWindow);
        await db.SaveChangesAsync(ct);
        db.ChangeTracker.Clear();

        BookingSeedBatch batch = BuildSeedBatch(seedInput, timeProvider.GetUtcNow());

        if (batch.EventSeats.Count > 0)
        {
            NpgsqlConnection conn = (NpgsqlConnection)db.Database.GetDbConnection();

            if (batch.Orders.Count > 0)
            {
                await CopyOrdersAsync(conn, batch.Orders, ct);
            }

            await CopyEventSeatsAsync(conn, batch.EventSeats, ct);

            if (batch.OrderItems.Count > 0)
            {
                await CopyOrderItemsAsync(conn, batch.OrderItems, ct);
            }

            if (batch.Tickets.Count > 0)
            {
                await CopyTicketsAsync(conn, batch.Tickets, ct);
            }
        }

        await tx.CommitAsync(ct);

        if (logger.IsEnabled(LogLevel.Information))
        {
            logger.LogInformation(
                "Successfully seeded Booking inventory for event {EventId} ({Status}): {TotalSeats} seats, {Orders} orders, {Tickets} tickets.",
                seedInput.EventId,
                seedInput.Status,
                batch.EventSeats.Count,
                batch.Orders.Count,
                batch.Tickets.Count);
        }
    }

    public async Task SeedEventsInventoryAsync(
        IReadOnlyList<BookingEventSeedInputDto> seedInputs,
        CancellationToken ct = default)
    {
        HashSet<Guid> existingEventIds = await db.EventSaleWindows
            .AsNoTracking()
            .Select(w => w.EventId)
            .ToHashSetAsync(ct);

        List<BookingEventSeedInputDto> missing = [.. seedInputs.Where(i => !existingEventIds.Contains(i.EventId))];
        if (missing.Count == 0)
        {
            logger.LogInformation("Booking module inventory is already seeded. Skipping seeder.");
            return;
        }

        foreach (BookingEventSeedInputDto item in missing)
        {
            await SeedEventInventoryAsync(item, ct);
        }
    }

    public Task ResetEventInventoryAsync(Guid eventId, CancellationToken ct = default) =>
        ResetEventsInventoryCoreAsync([eventId], ct);

    public async Task<int> ResetAllOnSaleInventoriesAsync(CancellationToken ct = default)
    {
        Guid[] onSaleEventIds = await db.EventSaleWindows
            .AsNoTracking()
            .Where(w => w.Status == SaleWindowStatus.OnSale)
            .Select(w => w.EventId)
            .ToArrayAsync(ct);

        if (onSaleEventIds.Length == 0)
        {
            return 0;
        }

        return await ResetEventsInventoryCoreAsync(onSaleEventIds, ct);
    }

    private async Task<int> ResetEventsInventoryCoreAsync(Guid[] eventIds, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        DateTimeOffset now = timeProvider.GetUtcNow();

        int affected = await db.EventSeats
            .Where(es => eventIds.Contains(es.EventId) && es.Status != EventSeatStatus.Available)
            .ExecuteUpdateAsync(s => s
                .SetProperty(e => e.Status, EventSeatStatus.Available)
                .SetProperty(e => e.OwnerUserId, (Guid?)null)
                .SetProperty(e => e.HeldUntil, (DateTimeOffset?)null)
                .SetProperty(e => e.CurrentOrderId, (Guid?)null)
                .SetProperty(e => e.UpdatedAt, (DateTimeOffset?)now), ct);

        await db.Tickets
            .Where(t => eventIds.Contains(t.Order.EventId))
            .ExecuteDeleteAsync(ct);

        await db.OrderItems
            .Where(oi => eventIds.Contains(oi.Order.EventId))
            .ExecuteDeleteAsync(ct);

        await db.Orders
            .Where(o => eventIds.Contains(o.EventId))
            .ExecuteDeleteAsync(ct);

        await tx.CommitAsync(ct);

        if (logger.IsEnabled(LogLevel.Information))
        {
            logger.LogInformation(
                "Reset booking inventory for {EventCount} event(s): {Count} seats reset to Available.",
                eventIds.Length,
                affected);
        }

        return affected;
    }

    public async Task ReSeedAsync(
        IReadOnlyList<BookingEventSeedInputDto> seedInputs,
        CancellationToken ct = default)
    {
        logger.LogWarning("ReSeeding Booking module: Truncating existing booking tables...");
        await db.Database.ExecuteSqlRawAsync(
            "TRUNCATE TABLE booking.tickets, booking.order_items, booking.orders, booking.event_seats, booking.event_sale_windows RESTART IDENTITY CASCADE;",
            ct);

        await SeedEventsInventoryAsync(seedInputs, ct);
    }

    internal static BookingSeedBatch BuildSeedBatch(BookingEventSeedInputDto seedInput, DateTimeOffset now)
    {
        if (seedInput.Status is SaleWindowStatus.SoldOut or SaleWindowStatus.Ended)
        {
            int seatCount = seedInput.Seats.Count;
            List<SeedOrderRow> orders = new((seatCount + 3) / 4);
            List<SeedEventSeatRow> eventSeats = new(seatCount);
            List<SeedOrderItemRow> orderItems = new(seatCount);
            List<SeedTicketRow> tickets = new(seatCount);

            DateTimeOffset orderCreatedAt = seedInput.SaleStartAt.AddHours(1).ToUniversalTime();
            DateTimeOffset orderExpiresAt = orderCreatedAt.AddMinutes(5);
            bool isEnded = seedInput.Status == SaleWindowStatus.Ended;
            string ticketStatus = (isEnded ? TicketStatus.Used : TicketStatus.Issued).ToString();
            DateTimeOffset? checkedInAt = isEnded ? seedInput.EventDate.ToUniversalTime() : null;
            string paidStatus = OrderStatus.Paid.ToString();
            string soldStatus = EventSeatStatus.Sold.ToString();

            foreach (BookingSeatBlueprintDto[] chunk in seedInput.Seats.Chunk(4))
            {
                Guid orderId = Guid.CreateVersion7();
                Guid userId = Guid.CreateVersion7();
                decimal totalAmount = 0m;

                foreach (BookingSeatBlueprintDto bp in chunk)
                {
                    totalAmount += bp.UnitPrice;
                    Guid eventSeatId = Guid.CreateVersion7();
                    Guid orderItemId = Guid.CreateVersion7();
                    Guid ticketId = Guid.CreateVersion7();

                    eventSeats.Add(new SeedEventSeatRow(
                        eventSeatId,
                        seedInput.EventId,
                        bp.SectionId,
                        bp.SeatId,
                        bp.TicketTierId,
                        bp.SectionName,
                        bp.RowLabel,
                        bp.SeatNumber,
                        bp.TierName,
                        bp.UnitPrice,
                        soldStatus,
                        userId,
                        null,
                        orderId,
                        orderCreatedAt));

                    orderItems.Add(new SeedOrderItemRow(
                        orderItemId,
                        orderId,
                        eventSeatId,
                        bp.SectionName,
                        $"{bp.RowLabel}-{bp.SeatNumber}",
                        bp.TierName,
                        bp.UnitPrice,
                        orderCreatedAt));

                    tickets.Add(new SeedTicketRow(
                        ticketId,
                        orderId,
                        seedInput.EventId,
                        eventSeatId,
                        userId,
                        $"TKT-{ticketId:N}".ToUpperInvariant(),
                        $"SEED|{ticketId:N}",
                        ticketStatus,
                        checkedInAt,
                        orderCreatedAt));
                }

                orders.Add(new SeedOrderRow(
                    orderId,
                    userId,
                    seedInput.EventId,
                    totalAmount,
                    seedInput.Currency,
                    paidStatus,
                    orderExpiresAt,
                    orderCreatedAt));
            }

            return new BookingSeedBatch(orders, eventSeats, orderItems, tickets);
        }

        DateTimeOffset createdAt = now.ToUniversalTime();
        string availableStatus = EventSeatStatus.Available.ToString();
        List<SeedEventSeatRow> availableSeats = new(seedInput.Seats.Count);

        foreach (BookingSeatBlueprintDto bp in seedInput.Seats)
        {
            availableSeats.Add(new SeedEventSeatRow(
                Guid.CreateVersion7(),
                seedInput.EventId,
                bp.SectionId,
                bp.SeatId,
                bp.TicketTierId,
                bp.SectionName,
                bp.RowLabel,
                bp.SeatNumber,
                bp.TierName,
                bp.UnitPrice,
                availableStatus,
                null,
                null,
                null,
                createdAt));
        }

        return new BookingSeedBatch([], availableSeats, [], []);
    }

    private static async Task CopyOrdersAsync(
        NpgsqlConnection conn,
        IReadOnlyList<SeedOrderRow> orders,
        CancellationToken ct)
    {
        await using NpgsqlBinaryImporter writer = await conn.BeginBinaryImportAsync(
            "COPY booking.orders (id, user_id, event_id, total_amount, currency, status, expires_at, created_at, updated_at) FROM STDIN (FORMAT BINARY)",
            ct);

        foreach (SeedOrderRow row in orders)
        {
            await writer.StartRowAsync(ct);
            await writer.WriteAsync(row.Id, NpgsqlDbType.Uuid, ct);
            await writer.WriteAsync(row.UserId, NpgsqlDbType.Uuid, ct);
            await writer.WriteAsync(row.EventId, NpgsqlDbType.Uuid, ct);
            await writer.WriteAsync(row.TotalAmount, NpgsqlDbType.Numeric, ct);
            await writer.WriteAsync(row.Currency, NpgsqlDbType.Varchar, ct);
            await writer.WriteAsync(row.Status, NpgsqlDbType.Varchar, ct);
            await writer.WriteAsync(row.ExpiresAt.ToUniversalTime(), NpgsqlDbType.TimestampTz, ct);
            await writer.WriteAsync(row.CreatedAt.ToUniversalTime(), NpgsqlDbType.TimestampTz, ct);
            await writer.WriteNullAsync(ct);
        }

        await writer.CompleteAsync(ct);
    }

    private static async Task CopyEventSeatsAsync(
        NpgsqlConnection conn,
        IReadOnlyList<SeedEventSeatRow> seats,
        CancellationToken ct)
    {
        await using NpgsqlBinaryImporter writer = await conn.BeginBinaryImportAsync(
            "COPY booking.event_seats (id, event_id, section_id, seat_id, ticket_tier_id, section_name, row_label, seat_number, tier_name, unit_price, status, owner_user_id, held_until, current_order_id, created_at, updated_at) FROM STDIN (FORMAT BINARY)",
            ct);

        foreach (SeedEventSeatRow row in seats)
        {
            await writer.StartRowAsync(ct);
            await writer.WriteAsync(row.Id, NpgsqlDbType.Uuid, ct);
            await writer.WriteAsync(row.EventId, NpgsqlDbType.Uuid, ct);
            await writer.WriteAsync(row.SectionId, NpgsqlDbType.Uuid, ct);
            await writer.WriteAsync(row.SeatId, NpgsqlDbType.Uuid, ct);
            await writer.WriteAsync(row.TicketTierId, NpgsqlDbType.Uuid, ct);
            await writer.WriteAsync(row.SectionName, NpgsqlDbType.Varchar, ct);
            await writer.WriteAsync(row.RowLabel, NpgsqlDbType.Varchar, ct);
            await writer.WriteAsync(row.SeatNumber, NpgsqlDbType.Integer, ct);
            await writer.WriteAsync(row.TierName, NpgsqlDbType.Varchar, ct);
            await writer.WriteAsync(row.UnitPrice, NpgsqlDbType.Numeric, ct);
            await writer.WriteAsync(row.Status, NpgsqlDbType.Varchar, ct);
            if (row.OwnerUserId.HasValue)
                await writer.WriteAsync(row.OwnerUserId.Value, NpgsqlDbType.Uuid, ct);
            else
                await writer.WriteNullAsync(ct);
            if (row.HeldUntil.HasValue)
                await writer.WriteAsync(row.HeldUntil.Value.ToUniversalTime(), NpgsqlDbType.TimestampTz, ct);
            else
                await writer.WriteNullAsync(ct);
            if (row.CurrentOrderId.HasValue)
                await writer.WriteAsync(row.CurrentOrderId.Value, NpgsqlDbType.Uuid, ct);
            else
                await writer.WriteNullAsync(ct);
            await writer.WriteAsync(row.CreatedAt.ToUniversalTime(), NpgsqlDbType.TimestampTz, ct);
            await writer.WriteNullAsync(ct);
        }

        await writer.CompleteAsync(ct);
    }

    private static async Task CopyOrderItemsAsync(
        NpgsqlConnection conn,
        IReadOnlyList<SeedOrderItemRow> items,
        CancellationToken ct)
    {
        await using NpgsqlBinaryImporter writer = await conn.BeginBinaryImportAsync(
            "COPY booking.order_items (id, order_id, event_seat_id, section_name, seat_label, tier_name, unit_price, created_at, updated_at) FROM STDIN (FORMAT BINARY)",
            ct);

        foreach (SeedOrderItemRow row in items)
        {
            await writer.StartRowAsync(ct);
            await writer.WriteAsync(row.Id, NpgsqlDbType.Uuid, ct);
            await writer.WriteAsync(row.OrderId, NpgsqlDbType.Uuid, ct);
            await writer.WriteAsync(row.EventSeatId, NpgsqlDbType.Uuid, ct);
            await writer.WriteAsync(row.SectionName, NpgsqlDbType.Varchar, ct);
            await writer.WriteAsync(row.SeatLabel, NpgsqlDbType.Varchar, ct);
            await writer.WriteAsync(row.TierName, NpgsqlDbType.Varchar, ct);
            await writer.WriteAsync(row.UnitPrice, NpgsqlDbType.Numeric, ct);
            await writer.WriteAsync(row.CreatedAt.ToUniversalTime(), NpgsqlDbType.TimestampTz, ct);
            await writer.WriteNullAsync(ct);
        }

        await writer.CompleteAsync(ct);
    }

    private static async Task CopyTicketsAsync(
        NpgsqlConnection conn,
        IReadOnlyList<SeedTicketRow> tickets,
        CancellationToken ct)
    {
        await using NpgsqlBinaryImporter writer = await conn.BeginBinaryImportAsync(
            "COPY booking.tickets (id, order_id, event_id, event_seat_id, user_id, ticket_code, qr_payload, status, checked_in_at, created_at, updated_at) FROM STDIN (FORMAT BINARY)",
            ct);

        foreach (SeedTicketRow row in tickets)
        {
            await writer.StartRowAsync(ct);
            await writer.WriteAsync(row.Id, NpgsqlDbType.Uuid, ct);
            await writer.WriteAsync(row.OrderId, NpgsqlDbType.Uuid, ct);
            await writer.WriteAsync(row.EventId, NpgsqlDbType.Uuid, ct);
            await writer.WriteAsync(row.EventSeatId, NpgsqlDbType.Uuid, ct);
            await writer.WriteAsync(row.UserId, NpgsqlDbType.Uuid, ct);
            await writer.WriteAsync(row.TicketCode, NpgsqlDbType.Varchar, ct);
            await writer.WriteAsync(row.QrPayload, NpgsqlDbType.Varchar, ct);
            await writer.WriteAsync(row.Status, NpgsqlDbType.Varchar, ct);
            if (row.CheckedInAt.HasValue)
                await writer.WriteAsync(row.CheckedInAt.Value.ToUniversalTime(), NpgsqlDbType.TimestampTz, ct);
            else
                await writer.WriteNullAsync(ct);
            await writer.WriteAsync(row.CreatedAt.ToUniversalTime(), NpgsqlDbType.TimestampTz, ct);
            await writer.WriteNullAsync(ct);
        }

        await writer.CompleteAsync(ct);
    }
}
