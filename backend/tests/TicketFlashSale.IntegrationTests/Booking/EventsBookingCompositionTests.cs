using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Testcontainers.PostgreSql;
using TicketFlashSale.API.Contracts;
using TicketFlashSale.API.Extensions;
using TicketFlashSale.Modules.Booking;
using TicketFlashSale.Modules.Booking.Contracts;
using TicketFlashSale.Modules.Booking.Data;
using TicketFlashSale.Modules.Booking.Data.Entities;
using TicketFlashSale.Modules.Events;
using TicketFlashSale.Modules.Events.Contracts;
using TicketFlashSale.Modules.Events.Data;
using TicketFlashSale.Modules.Identity;
using TicketFlashSale.Modules.Payments;

namespace TicketFlashSale.IntegrationTests.Booking;

public sealed class BookingCompositionWebAppFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:17-alpine").Build();

    public string ConnectionString => _postgres.GetConnectionString();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("IntegrationTesting");
        builder.UseSetting("ConnectionStrings:Database", _postgres.GetConnectionString());
        builder.UseSetting("Jwt:SecretKey", "integration-test-super-secret-signing-key-at-least-32-bytes!");
        builder.UseSetting("Jwt:Issuer", "TicketFlashSale.IntegrationTests");
        builder.UseSetting("Jwt:Audience", "TicketFlashSale.IntegrationTests.Client");
        builder.UseSetting("Cors:AllowedOrigins:0", "http://localhost:3000");
        builder.UseSetting("RateLimiting:PublicReadPermitLimit", "500");
        builder.UseSetting("Booking:TicketSigningKey", "integration-test-ticket-qr-signing-key-at-least-32-bytes!");
        builder.UseSetting("Booking:ExpirationScanner:Enabled", "false");
        builder.UseSetting("Payments:Provider", "MockPay");
        builder.UseSetting("Payments:EnableMockSimulation", "false");
    }

    public async Task InitializeAsync()
    {
        await _postgres.StartAsync();
        await Services.MigrateIdentitySchemaAsync();
        await Services.MigrateEventsSchemaAsync();
        await Services.MigrateBookingSchemaAsync();
        await Services.MigratePaymentsSchemaAsync();
        await Services.SeedEventsAsync();

        IReadOnlyList<EventSeedBlueprintDto> blueprints = await Services.GetSeedBlueprintsAsync();
        blueprints.Should().NotBeEmpty();
        await Services.SeedBookingInventoryAsync([.. blueprints.Select(DevelopmentSetupExtensions.ToBookingSeedInput)]);
    }

    public new async Task DisposeAsync()
    {
        await base.DisposeAsync();
        await _postgres.DisposeAsync();
    }
}

public class EventsBookingCompositionTests(BookingCompositionWebAppFactory factory)
    : IClassFixture<BookingCompositionWebAppFactory>
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new System.Text.Json.Serialization.JsonStringEnumConverter() }
    };

    [Fact]
    public async Task Healthz_LiveAndReady_ShouldReturnOk_WhenPostgresIsHealthy()
    {
        using HttpClient client = factory.CreateClient();

        HttpResponseMessage liveResponse = await client.GetAsync("/healthz/live");
        HttpResponseMessage readyResponse = await client.GetAsync("/healthz/ready");

        liveResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        readyResponse.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task GetEventDetails_ShouldComposeEventsAndBookingData_With10000AvailableSeats()
    {
        using HttpClient client = factory.CreateClient();

        HttpResponseMessage response = await client.GetAsync($"/api/v1/events/{EventsDataSeeder.FlagshipEventId}");

        response.StatusCode.Should().Be(HttpStatusCode.OK);

        EventDetailsDto? dto = await response.Content.ReadFromJsonAsync<EventDetailsDto>(JsonOptions);
        dto.Should().NotBeNull();
        dto!.Id.Should().Be(EventsDataSeeder.FlagshipEventId);
        dto.IsOnSale.Should().BeTrue();
        dto.Sections.Should().HaveCount(40);
        dto.Sections.Sum(s => s.AvailableSeats).Should().Be(10_000);
        dto.Sections.Should().AllSatisfy(s => s.StartingPrice.Should().BeGreaterThan(0));
    }

    [Fact]
    public async Task GetSectionSeats_ShouldReturnAvailableSeats_And404ForUnknownSection()
    {
        using HttpClient client = factory.CreateClient();

        EventDetailsDto? eventDetails = await client.GetFromJsonAsync<EventDetailsDto>(
            $"/api/v1/events/{EventsDataSeeder.FlagshipEventId}",
            JsonOptions);
        eventDetails.Should().NotBeNull();

        Guid firstSectionId = eventDetails!.Sections[0].SectionId;

        HttpResponseMessage seatMapResponse = await client.GetAsync(
            $"/api/v1/events/{EventsDataSeeder.FlagshipEventId}/sections/{firstSectionId}/seats");

        seatMapResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        SectionSeatMapDto? seatMap = await seatMapResponse.Content.ReadFromJsonAsync<SectionSeatMapDto>(JsonOptions);
        seatMap.Should().NotBeNull();
        seatMap!.SectionId.Should().Be(firstSectionId);
        seatMap.Seats.Should().HaveCount(256);
        seatMap.Seats.Should().AllSatisfy(seat => seat.Status.Should().Be(EventSeatStatus.Available));

        HttpResponseMessage notFoundResponse = await client.GetAsync(
            $"/api/v1/events/{EventsDataSeeder.FlagshipEventId}/sections/{Guid.NewGuid()}/seats");
        notFoundResponse.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task GetEventDetails_And_GetSectionSeats_ShouldTreatExpiredHeldSeatAsAvailable()
    {
        await using AsyncServiceScope scope = factory.Services.CreateAsyncScope();
        BookingDbContext db = scope.ServiceProvider.GetRequiredService<BookingDbContext>();

        var targetSeat = await db.EventSeats
            .AsNoTracking()
            .Where(es => es.EventId == EventsDataSeeder.FlagshipEventId)
            .Select(es => new { es.Id, es.SectionId, es.SectionName, es.RowLabel, es.SeatNumber, es.TierName, es.UnitPrice })
            .FirstAsync();

        string currency = await db.EventSaleWindows
            .AsNoTracking()
            .Where(w => w.EventId == EventsDataSeeder.FlagshipEventId)
            .Select(w => w.Currency)
            .SingleAsync();

        Guid userId = Guid.NewGuid();
        DateTimeOffset expiredAt = DateTimeOffset.UtcNow.AddMinutes(-1);
        Order order = new(userId, EventsDataSeeder.FlagshipEventId, targetSeat.UnitPrice, currency, expiredAt);

        try
        {
            db.Orders.Add(order);
            await db.SaveChangesAsync();

            db.OrderItems.Add(new OrderItem(
                order.Id,
                targetSeat.Id,
                targetSeat.SectionName,
                $"{targetSeat.RowLabel}-{targetSeat.SeatNumber}",
                targetSeat.TierName,
                targetSeat.UnitPrice));
            await db.SaveChangesAsync();

            await db.EventSeats
                .Where(es => es.Id == targetSeat.Id)
                .ExecuteUpdateAsync(s => s
                    .SetProperty(e => e.Status, EventSeatStatus.Held)
                    .SetProperty(e => e.OwnerUserId, (Guid?)userId)
                    .SetProperty(e => e.HeldUntil, (DateTimeOffset?)expiredAt)
                    .SetProperty(e => e.CurrentOrderId, (Guid?)order.Id));

            using HttpClient client = factory.CreateClient();

            EventDetailsDto? eventDetails = await client.GetFromJsonAsync<EventDetailsDto>(
                $"/api/v1/events/{EventsDataSeeder.FlagshipEventId}",
                JsonOptions);
            eventDetails.Should().NotBeNull();
            eventDetails!.Sections.Sum(s => s.AvailableSeats).Should().Be(10_000);

            SectionSeatMapDto? seatMap = await client.GetFromJsonAsync<SectionSeatMapDto>(
                $"/api/v1/events/{EventsDataSeeder.FlagshipEventId}/sections/{targetSeat.SectionId}/seats",
                JsonOptions);
            seatMap.Should().NotBeNull();
            seatMap!.Seats.Single(s => s.Id == targetSeat.Id).Status.Should().Be(EventSeatStatus.Available);
        }
        finally
        {
            db.ChangeTracker.Clear();
            await db.EventSeats
                .Where(es => es.Id == targetSeat.Id)
                .ExecuteUpdateAsync(s => s
                    .SetProperty(e => e.Status, EventSeatStatus.Available)
                    .SetProperty(e => e.OwnerUserId, (Guid?)null)
                    .SetProperty(e => e.HeldUntil, (DateTimeOffset?)null)
                    .SetProperty(e => e.CurrentOrderId, (Guid?)null));
            await db.OrderItems.Where(oi => oi.OrderId == order.Id).ExecuteDeleteAsync();
            await db.Orders.Where(o => o.Id == order.Id).ExecuteDeleteAsync();
        }
    }

    [Fact]
    public async Task ResetBookingInventoryAsync_ShouldClearHeldAndConfirmedGraph_WithoutForeignKeyViolation()
    {
        await using AsyncServiceScope scope = factory.Services.CreateAsyncScope();
        BookingDbContext db = scope.ServiceProvider.GetRequiredService<BookingDbContext>();

        var targetSeat = await db.EventSeats
            .AsNoTracking()
            .Where(es => es.EventId == EventsDataSeeder.FlagshipEventId)
            .Select(es => new { es.Id, es.SectionName, es.RowLabel, es.SeatNumber, es.TierName, es.UnitPrice })
            .FirstAsync();

        string currency = await db.EventSaleWindows
            .AsNoTracking()
            .Where(w => w.EventId == EventsDataSeeder.FlagshipEventId)
            .Select(w => w.Currency)
            .SingleAsync();

        Guid userId = Guid.NewGuid();
        DateTimeOffset expiresAt = DateTimeOffset.UtcNow.AddMinutes(5);

        try
        {
            Order order = new(userId, EventsDataSeeder.FlagshipEventId, targetSeat.UnitPrice, currency, expiresAt);
            db.Orders.Add(order);
            await db.SaveChangesAsync();

            db.OrderItems.Add(new OrderItem(
                order.Id,
                targetSeat.Id,
                targetSeat.SectionName,
                $"{targetSeat.RowLabel}-{targetSeat.SeatNumber}",
                targetSeat.TierName,
                targetSeat.UnitPrice));
            db.Tickets.Add(new Ticket(
                order.Id,
                EventsDataSeeder.FlagshipEventId,
                targetSeat.Id,
                userId,
                $"TKT-{Guid.NewGuid():N}"[..16],
                "QR-TEST-PAYLOAD"));
            await db.SaveChangesAsync();

            await db.EventSeats
                .Where(es => es.Id == targetSeat.Id)
                .ExecuteUpdateAsync(s => s
                    .SetProperty(e => e.Status, EventSeatStatus.Held)
                    .SetProperty(e => e.OwnerUserId, (Guid?)userId)
                    .SetProperty(e => e.HeldUntil, (DateTimeOffset?)expiresAt)
                    .SetProperty(e => e.CurrentOrderId, (Guid?)order.Id));

            await factory.Services.ResetBookingInventoryAsync(EventsDataSeeder.FlagshipEventId);

            db.ChangeTracker.Clear();
            (await db.Tickets.CountAsync(t => t.EventId == EventsDataSeeder.FlagshipEventId)).Should().Be(0);
            (await db.OrderItems.CountAsync(oi => oi.Order.EventId == EventsDataSeeder.FlagshipEventId)).Should().Be(0);
            (await db.Orders.CountAsync(o => o.EventId == EventsDataSeeder.FlagshipEventId)).Should().Be(0);

            EventSeat resetSeat = await db.EventSeats.AsNoTracking().SingleAsync(es => es.Id == targetSeat.Id);
            resetSeat.Status.Should().Be(EventSeatStatus.Available);
            resetSeat.OwnerUserId.Should().BeNull();
            resetSeat.HeldUntil.Should().BeNull();
            resetSeat.CurrentOrderId.Should().BeNull();
        }
        finally
        {
            await factory.Services.ResetBookingInventoryAsync(EventsDataSeeder.FlagshipEventId);
        }
    }

    [Fact]
    public async Task BookingDatabaseInvariants_ShouldRejectInvalidHeldSeatAndDuplicateActiveTicket()
    {
        await using NpgsqlConnection conn = new(factory.ConnectionString);
        await conn.OpenAsync();

        await using AsyncServiceScope scope = factory.Services.CreateAsyncScope();
        BookingDbContext db = scope.ServiceProvider.GetRequiredService<BookingDbContext>();

        Guid targetSeatId = await db.EventSeats
            .AsNoTracking()
            .Where(es => es.EventId == EventsDataSeeder.FlagshipEventId)
            .Select(es => es.Id)
            .FirstAsync();

        Guid user1 = Guid.NewGuid();
        Guid user2 = Guid.NewGuid();
        Order order1 = new(user1, EventsDataSeeder.FlagshipEventId, 150.00m, "USD", DateTimeOffset.UtcNow.AddMinutes(5));
        Order order2 = new(user2, EventsDataSeeder.FlagshipEventId, 150.00m, "USD", DateTimeOffset.UtcNow.AddMinutes(5));

        try
        {
            db.Orders.AddRange(order1, order2);
            await db.SaveChangesAsync();

            // 1. CHECK constraint ck_event_seats_state_invariant must reject invalid Held, Sold, and Available combinations
            await using (NpgsqlCommand invalidHoldCmd = conn.CreateCommand())
            {
                invalidHoldCmd.CommandText = """
                    UPDATE booking.event_seats
                    SET status = 'Held', owner_user_id = NULL, held_until = NULL, current_order_id = NULL
                    WHERE id = @seatId
                    """;
                invalidHoldCmd.Parameters.AddWithValue("seatId", targetSeatId);

                Func<Task> act = async () => await invalidHoldCmd.ExecuteNonQueryAsync();
                PostgresException ex = (await act.Should().ThrowAsync<PostgresException>()).Which;
                ex.SqlState.Should().Be(PostgresErrorCodes.CheckViolation);
                ex.ConstraintName.Should().Be("ck_event_seats_state_invariant");
            }

            await using (NpgsqlCommand invalidSoldCmd = conn.CreateCommand())
            {
                invalidSoldCmd.CommandText = """
                    UPDATE booking.event_seats
                    SET status = 'Sold', owner_user_id = @userId, held_until = @heldUntil, current_order_id = @orderId
                    WHERE id = @seatId
                    """;
                invalidSoldCmd.Parameters.AddWithValue("seatId", targetSeatId);
                invalidSoldCmd.Parameters.AddWithValue("userId", user1);
                invalidSoldCmd.Parameters.AddWithValue("heldUntil", DateTimeOffset.UtcNow.AddMinutes(5));
                invalidSoldCmd.Parameters.AddWithValue("orderId", order1.Id);

                Func<Task> act = async () => await invalidSoldCmd.ExecuteNonQueryAsync();
                PostgresException ex = (await act.Should().ThrowAsync<PostgresException>()).Which;
                ex.SqlState.Should().Be(PostgresErrorCodes.CheckViolation);
                ex.ConstraintName.Should().Be("ck_event_seats_state_invariant");
            }

            await using (NpgsqlCommand invalidAvailableCmd = conn.CreateCommand())
            {
                invalidAvailableCmd.CommandText = """
                    UPDATE booking.event_seats
                    SET status = 'Available', owner_user_id = @userId, held_until = NULL, current_order_id = NULL
                    WHERE id = @seatId
                    """;
                invalidAvailableCmd.Parameters.AddWithValue("seatId", targetSeatId);
                invalidAvailableCmd.Parameters.AddWithValue("userId", user1);

                Func<Task> act = async () => await invalidAvailableCmd.ExecuteNonQueryAsync();
                PostgresException ex = (await act.Should().ThrowAsync<PostgresException>()).Which;
                ex.SqlState.Should().Be(PostgresErrorCodes.CheckViolation);
                ex.ConstraintName.Should().Be("ck_event_seats_state_invariant");
            }

            // 2. Partial unique index ux_tickets_active_event_seat must reject two active (non-Voided) tickets for the same seat

            Ticket ticket1 = new(
                order1.Id,
                EventsDataSeeder.FlagshipEventId,
                targetSeatId,
                user1,
                $"TKT-{Guid.NewGuid():N}"[..16],
                "QR-TEST-1");
            db.Tickets.Add(ticket1);
            await db.SaveChangesAsync();

            Ticket ticket2 = new(
                order2.Id,
                EventsDataSeeder.FlagshipEventId,
                targetSeatId,
                user2,
                $"TKT-{Guid.NewGuid():N}"[..16],
                "QR-TEST-2");
            db.Tickets.Add(ticket2);

            Func<Task> actDuplicateTicket = async () => await db.SaveChangesAsync();
            DbUpdateException dbEx = (await actDuplicateTicket.Should().ThrowAsync<DbUpdateException>()).Which;
            PostgresException pgEx = dbEx.InnerException.Should().BeOfType<PostgresException>().Subject;
            pgEx.SqlState.Should().Be(PostgresErrorCodes.UniqueViolation);
            pgEx.ConstraintName.Should().Be("ux_tickets_active_event_seat");

            // 3. After voiding ticket1 (refund/seat recycling), inserting ticket2 for the recycled seat must succeed
            db.ChangeTracker.Clear();
            await db.Tickets
                .Where(t => t.Id == ticket1.Id)
                .ExecuteUpdateAsync(s => s.SetProperty(t => t.Status, TicketStatus.Voided));

            Ticket recycledTicket = new(
                order2.Id,
                EventsDataSeeder.FlagshipEventId,
                targetSeatId,
                user2,
                $"TKT-{Guid.NewGuid():N}"[..16],
                "QR-TEST-2");
            db.Tickets.Add(recycledTicket);
            await db.SaveChangesAsync();
            recycledTicket.Status.Should().Be(TicketStatus.Issued);
        }
        finally
        {
            db.ChangeTracker.Clear();
            await db.Tickets.Where(t => t.OrderId == order1.Id || t.OrderId == order2.Id).ExecuteDeleteAsync();
            await db.Orders.Where(o => o.Id == order1.Id || o.Id == order2.Id).ExecuteDeleteAsync();
        }
    }

    [Fact]
    public async Task SeedAllNonDraftStadiumEvents_ShouldBeIdempotentAndExpose40StadiumBlocks()
    {
        await using AsyncServiceScope beforeScope = factory.Services.CreateAsyncScope();
        EventsDbContext eventsDbBefore = beforeScope.ServiceProvider.GetRequiredService<EventsDbContext>();
        BookingDbContext bookingDbBefore = beforeScope.ServiceProvider.GetRequiredService<BookingDbContext>();

        int initialEventsCount = await eventsDbBefore.Events.CountAsync();
        int initialSaleWindowsCount = await bookingDbBefore.EventSaleWindows.CountAsync();
        int initialSeatsCount = await bookingDbBefore.EventSeats.CountAsync();
        int initialOrdersCount = await bookingDbBefore.Orders.CountAsync();
        int initialTicketsCount = await bookingDbBefore.Tickets.CountAsync();

        initialEventsCount.Should().Be(20);
        initialSaleWindowsCount.Should().Be(15);
        initialSeatsCount.Should().Be(150_000);
        initialOrdersCount.Should().Be(8 * 2_500);
        initialTicketsCount.Should().Be(8 * 10_000);

        // Run both seeders a second time — counts must remain unchanged
        await factory.Services.SeedEventsAsync();
        IReadOnlyList<EventSeedBlueprintDto> blueprints = await factory.Services.GetSeedBlueprintsAsync();
        await factory.Services.SeedBookingInventoryAsync([.. blueprints.Select(DevelopmentSetupExtensions.ToBookingSeedInput)]);

        await using AsyncServiceScope afterScope = factory.Services.CreateAsyncScope();
        EventsDbContext eventsDbAfter = afterScope.ServiceProvider.GetRequiredService<EventsDbContext>();
        BookingDbContext bookingDbAfter = afterScope.ServiceProvider.GetRequiredService<BookingDbContext>();

        (await eventsDbAfter.Events.CountAsync()).Should().Be(initialEventsCount);
        (await bookingDbAfter.EventSaleWindows.CountAsync()).Should().Be(initialSaleWindowsCount);
        (await bookingDbAfter.EventSeats.CountAsync()).Should().Be(initialSeatsCount);
        (await bookingDbAfter.Orders.CountAsync()).Should().Be(initialOrdersCount);
        (await bookingDbAfter.Tickets.CountAsync()).Should().Be(initialTicketsCount);

        using HttpClient client = factory.CreateClient();

        HttpResponseMessage onSaleResponse = await client.GetAsync($"/api/v1/events/{EventsDataSeeder.SupernovaConcertEventId}");
        onSaleResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        EventDetailsDto? onSaleDto = await onSaleResponse.Content.ReadFromJsonAsync<EventDetailsDto>(JsonOptions);
        onSaleDto.Should().NotBeNull();
        onSaleDto!.IsOnSale.Should().BeTrue();
        onSaleDto.Sections.Should().HaveCount(40);
        onSaleDto.Sections.Sum(s => s.AvailableSeats).Should().Be(10_000);

        Guid publishedEventId = await eventsDbAfter.Events
            .Where(e => e.Status == EventStatus.Published)
            .Select(e => e.Id)
            .FirstAsync();
        HttpResponseMessage publishedResponse = await client.GetAsync($"/api/v1/events/{publishedEventId}");
        publishedResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        EventDetailsDto? publishedDto = await publishedResponse.Content.ReadFromJsonAsync<EventDetailsDto>(JsonOptions);
        publishedDto.Should().NotBeNull();
        publishedDto!.Sections.Should().HaveCount(40);
        publishedDto.Sections.Should().AllSatisfy(s => s.StartingPrice.Should().NotBeNull());
        publishedDto.Sections.Sum(s => s.AvailableSeats).Should().Be(10_000);

        Guid soldOutEventId = await eventsDbAfter.Events
            .Where(e => e.Status == EventStatus.SoldOut)
            .Select(e => e.Id)
            .FirstAsync();
        HttpResponseMessage soldOutResponse = await client.GetAsync($"/api/v1/events/{soldOutEventId}");
        soldOutResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        EventDetailsDto? soldOutDto = await soldOutResponse.Content.ReadFromJsonAsync<EventDetailsDto>(JsonOptions);
        soldOutDto.Should().NotBeNull();
        soldOutDto!.Sections.Should().HaveCount(40);
        soldOutDto.Sections.Sum(s => s.AvailableSeats).Should().Be(0);
    }
}
