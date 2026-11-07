using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using TicketFlashSale.Modules.Booking.Contracts;
using TicketFlashSale.Modules.Booking.Data.Entities;

namespace TicketFlashSale.Modules.Booking.Data;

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

        bool originalAutoDetect = db.ChangeTracker.AutoDetectChangesEnabled;
        db.ChangeTracker.AutoDetectChangesEnabled = false;

        try
        {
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

            if (seedInput.Seats.Count > 0)
            {
                List<EventSeat> seats = CreateEventSeats(seedInput);

                foreach (EventSeat[] batch in seats.Chunk(2000))
                {
                    await db.EventSeats.AddRangeAsync(batch, ct);
                    await db.SaveChangesAsync(ct);
                    db.ChangeTracker.Clear();
                }
            }

            await tx.CommitAsync(ct);

            if (logger.IsEnabled(LogLevel.Information))
            {
                logger.LogInformation(
                    "Successfully seeded Booking inventory for event {EventId}: {TotalSeats} EventSeats (100% Available).",
                    seedInput.EventId,
                    seedInput.Seats.Count);
            }
        }
        finally
        {
            db.ChangeTracker.AutoDetectChangesEnabled = originalAutoDetect;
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

    public async Task ResetEventInventoryAsync(Guid eventId, CancellationToken ct = default)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);

        int affected = await db.EventSeats
            .Where(es => es.EventId == eventId && es.Status != EventSeatStatus.Available)
            .ExecuteUpdateAsync(s => s
                .SetProperty(e => e.Status, EventSeatStatus.Available)
                .SetProperty(e => e.OwnerUserId, (Guid?)null)
                .SetProperty(e => e.HeldUntil, (DateTimeOffset?)null)
                .SetProperty(e => e.CurrentOrderId, (Guid?)null)
                .SetProperty(e => e.UpdatedAt, (DateTimeOffset?)timeProvider.GetUtcNow()), ct);

        await db.Tickets
            .Where(t => t.EventId == eventId)
            .ExecuteDeleteAsync(ct);

        await db.OrderItems
            .Where(oi => oi.Order.EventId == eventId)
            .ExecuteDeleteAsync(ct);

        await db.Orders
            .Where(o => o.EventId == eventId)
            .ExecuteDeleteAsync(ct);

        await tx.CommitAsync(ct);

        if (logger.IsEnabled(LogLevel.Information))
        {
            logger.LogInformation(
                "Reset booking inventory for {EventId}: {Count} seats reset to Available.",
                eventId,
                affected);
        }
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

    internal static List<EventSeat> CreateEventSeats(BookingEventSeedInputDto seedInput)
    {
        List<EventSeat> seats = new(seedInput.Seats.Count);

        foreach (BookingSeatBlueprintDto bp in seedInput.Seats)
        {
            seats.Add(new EventSeat(
                seedInput.EventId,
                bp.SectionId,
                bp.SeatId,
                bp.TicketTierId,
                bp.SectionName,
                bp.RowLabel,
                bp.SeatNumber,
                bp.TierName,
                bp.UnitPrice));
        }

        return seats;
    }
}
