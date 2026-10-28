using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TicketFlashSale.Modules.Booking.Contracts;
using TicketFlashSale.Modules.Booking.Data;
using TicketFlashSale.Modules.Booking.Data.Entities;
using TicketFlashSale.Modules.Booking.Services;
using TicketFlashSale.Modules.Events.Data;

namespace TicketFlashSale.IntegrationTests.Booking;

[Collection(BookingOrdersCollectionDefinition.Name)]
public sealed class OrderExpirationScannerTests(BookingOrdersFixture fixture)
{
    private readonly AtomicCasOrdersWebAppFactory _factory = fixture.AtomicCas;

    [Fact]
    public async Task RunSweepCycleAsync_BatchExpirationAndSeatRelease_ShouldExpireOnlyExpiredOrdersAndLeaveValidOrderHeld()
    {
        try
        {
            IReadOnlyList<Guid> seats = await _factory.GetAvailableSeatIdsAsync(4);
            using HttpClient user1Client = _factory.CreateAuthorizedClient(Guid.NewGuid());
            using HttpClient user2Client = _factory.CreateAuthorizedClient(Guid.NewGuid());
            using HttpClient user3Client = _factory.CreateAuthorizedClient(Guid.NewGuid());

            // 2 orders created at T0 (expire at T0 + 5m)
            OrderDetailsDto expiredOrder1 = (await (await user1Client.PostAsJsonAsync(
                "/api/v1/orders",
                new CreateOrderRequest(EventsDataSeeder.FlagshipEventId, [seats[0]])))
                .Content.ReadFromJsonAsync<OrderDetailsDto>(OrdersWebAppFactory.JsonOptions))!;

            OrderDetailsDto expiredOrder2 = (await (await user2Client.PostAsJsonAsync(
                "/api/v1/orders",
                new CreateOrderRequest(EventsDataSeeder.FlagshipEventId, [seats[1], seats[2]])))
                .Content.ReadFromJsonAsync<OrderDetailsDto>(OrdersWebAppFactory.JsonOptions))!;

            // Advance 3m and create 1 valid order (expires at T0 + 8m)
            _factory.Clock.Advance(TimeSpan.FromMinutes(3));

            OrderDetailsDto validOrder = (await (await user3Client.PostAsJsonAsync(
                "/api/v1/orders",
                new CreateOrderRequest(EventsDataSeeder.FlagshipEventId, [seats[3]])))
                .Content.ReadFromJsonAsync<OrderDetailsDto>(OrdersWebAppFactory.JsonOptions))!;

            // Advance 2m 1s -> T0 + 5m 1s: first 2 expired, 3rd still valid
            _factory.Clock.Advance(TimeSpan.FromMinutes(2) + TimeSpan.FromSeconds(1));
            DateTimeOffset sweepTime = _factory.Clock.GetUtcNow();

            int expiredCount = await _factory.Services
                .GetRequiredService<OrderExpirationScanner>()
                .RunSweepCycleAsync(CancellationToken.None);

            expiredCount.Should().Be(2);

            await using AsyncServiceScope verifyScope = _factory.Services.CreateAsyncScope();
            BookingDbContext db = verifyScope.ServiceProvider.GetRequiredService<BookingDbContext>();

            Order dbExpired1 = await db.Orders.AsNoTracking().SingleAsync(o => o.Id == expiredOrder1.OrderId);
            Order dbExpired2 = await db.Orders.AsNoTracking().SingleAsync(o => o.Id == expiredOrder2.OrderId);
            Order dbValid = await db.Orders.AsNoTracking().SingleAsync(o => o.Id == validOrder.OrderId);

            dbExpired1.Status.Should().Be(OrderStatus.Expired);
            dbExpired1.UpdatedAt.Should().NotBeNull();
            dbExpired1.UpdatedAt!.Value.Should().BeCloseTo(sweepTime, TimeSpan.FromMicroseconds(10));

            dbExpired2.Status.Should().Be(OrderStatus.Expired);
            dbExpired2.UpdatedAt.Should().NotBeNull();
            dbExpired2.UpdatedAt!.Value.Should().BeCloseTo(sweepTime, TimeSpan.FromMicroseconds(10));

            dbValid.Status.Should().Be(OrderStatus.Pending);

            List<EventSeat> releasedSeats = await db.EventSeats
                .AsNoTracking()
                .Where(es => es.Id == seats[0] || es.Id == seats[1] || es.Id == seats[2])
                .ToListAsync();
            releasedSeats.Should().AllSatisfy(s =>
            {
                s.Status.Should().Be(EventSeatStatus.Available);
                s.OwnerUserId.Should().BeNull();
                s.HeldUntil.Should().BeNull();
                s.CurrentOrderId.Should().BeNull();
                s.UpdatedAt.Should().NotBeNull();
            });

            EventSeat heldSeat = await db.EventSeats.AsNoTracking().SingleAsync(es => es.Id == seats[3]);
            heldSeat.Status.Should().Be(EventSeatStatus.Held);
            heldSeat.CurrentOrderId.Should().Be(validOrder.OrderId);
        }
        finally
        {
            await _factory.ResetFlagshipInventoryAsync();
        }
    }

    [Fact]
    public async Task RunSweepCycleAsync_ReclaimedSeatSafety_ShouldReleaseOnlyUnclaimedSeatAndNeverTouchUserBReclaimedSeat()
    {
        try
        {
            IReadOnlyList<Guid> seats = await _factory.GetAvailableSeatIdsAsync(2);
            Guid seat1 = seats[0];
            Guid seat2 = seats[1];

            Guid userA = Guid.NewGuid();
            Guid userB = Guid.NewGuid();
            using HttpClient clientA = _factory.CreateAuthorizedClient(userA);
            using HttpClient clientB = _factory.CreateAuthorizedClient(userB);

            // User A creates Order A [S1, S2]
            OrderDetailsDto orderA = (await (await clientA.PostAsJsonAsync(
                "/api/v1/orders",
                new CreateOrderRequest(EventsDataSeeder.FlagshipEventId, [seat1, seat2])))
                .Content.ReadFromJsonAsync<OrderDetailsDto>(OrdersWebAppFactory.JsonOptions))!;

            // Advance +5m 1s -> Order A expired
            _factory.Clock.Advance(TimeSpan.FromMinutes(5) + TimeSpan.FromSeconds(1));

            // User B reclaims S1 via Inline CAS -> Order B
            HttpResponseMessage reclaimResp = await clientB.PostAsJsonAsync(
                "/api/v1/orders",
                new CreateOrderRequest(EventsDataSeeder.FlagshipEventId, [seat1]));
            reclaimResp.StatusCode.Should().Be(HttpStatusCode.Created);
            OrderDetailsDto orderB = (await reclaimResp.Content.ReadFromJsonAsync<OrderDetailsDto>(OrdersWebAppFactory.JsonOptions))!;

            // Run OrderExpirationScanner
            int expiredCount = await _factory.Services
                .GetRequiredService<OrderExpirationScanner>()
                .RunSweepCycleAsync(CancellationToken.None);

            expiredCount.Should().Be(1);

            await using AsyncServiceScope verifyScope = _factory.Services.CreateAsyncScope();
            BookingDbContext db = verifyScope.ServiceProvider.GetRequiredService<BookingDbContext>();

            (await db.Orders.AsNoTracking().SingleAsync(o => o.Id == orderA.OrderId)).Status.Should().Be(OrderStatus.Expired);
            (await db.Orders.AsNoTracking().SingleAsync(o => o.Id == orderB.OrderId)).Status.Should().Be(OrderStatus.Pending);

            // S2 becomes Available
            EventSeat dbSeat2 = await db.EventSeats.AsNoTracking().SingleAsync(es => es.Id == seat2);
            dbSeat2.Status.Should().Be(EventSeatStatus.Available);
            dbSeat2.OwnerUserId.Should().BeNull();
            dbSeat2.HeldUntil.Should().BeNull();
            dbSeat2.CurrentOrderId.Should().BeNull();

            // S1 MUST remain owned by User B (CurrentOrderId == Order B)
            EventSeat dbSeat1 = await db.EventSeats.AsNoTracking().SingleAsync(es => es.Id == seat1);
            dbSeat1.Status.Should().Be(EventSeatStatus.Held);
            dbSeat1.OwnerUserId.Should().Be(userB);
            dbSeat1.CurrentOrderId.Should().Be(orderB.OrderId);
        }
        finally
        {
            await _factory.ResetFlagshipInventoryAsync();
        }
    }

    [Fact]
    public async Task RunSweepCycleAsync_AdaptiveDrainAndMaxConsecutiveBatchesCap_ShouldDrainAcrossBatchesAndRespectCap()
    {
        try
        {
            // --- Part 1: Adaptive Drain (BatchSize = 5, MaxConsecutiveBatches = 10, 12 expired orders -> 3 batches = 12 drained) ---
            await using (WebApplicationFactory<Program> drainFactory = _factory.WithWebHostBuilder(builder =>
            {
                builder.UseSetting("Booking:ExpirationScanner:BatchSize", "5");
                builder.UseSetting("Booking:ExpirationScanner:MaxConsecutiveBatches", "10");
                builder.UseSetting("Booking:ExpirationScanner:AdaptiveDrainDelayMs", "0");
            }))
            {
                IReadOnlyList<Guid> seats12 = await _factory.GetAvailableSeatIdsAsync(12);
                foreach (Guid seatId in seats12)
                {
                    using HttpClient client = _factory.CreateAuthorizedClient(Guid.NewGuid());
                    HttpResponseMessage resp = await client.PostAsJsonAsync(
                        "/api/v1/orders",
                        new CreateOrderRequest(EventsDataSeeder.FlagshipEventId, [seatId]));
                    resp.StatusCode.Should().Be(HttpStatusCode.Created);
                }

                _factory.Clock.Advance(TimeSpan.FromMinutes(5) + TimeSpan.FromSeconds(1));

                int drained = await drainFactory.Services
                    .GetRequiredService<OrderExpirationScanner>()
                    .RunSweepCycleAsync(CancellationToken.None);

                drained.Should().Be(12);

                await using AsyncServiceScope scope = drainFactory.Services.CreateAsyncScope();
                BookingDbContext db = scope.ServiceProvider.GetRequiredService<BookingDbContext>();
                (await db.Orders.CountAsync(o => o.EventId == EventsDataSeeder.FlagshipEventId && o.Status == OrderStatus.Pending)).Should().Be(0);
                (await db.Orders.CountAsync(o => o.EventId == EventsDataSeeder.FlagshipEventId && o.Status == OrderStatus.Expired)).Should().Be(12);
            }

            await _factory.ResetFlagshipInventoryAsync();

            // --- Part 2: MaxConsecutiveBatches Cap (BatchSize = 5, MaxConsecutiveBatches = 2, 12 expired orders -> stops at 10) ---
            await using (WebApplicationFactory<Program> cappedFactory = _factory.WithWebHostBuilder(builder =>
            {
                builder.UseSetting("Booking:ExpirationScanner:BatchSize", "5");
                builder.UseSetting("Booking:ExpirationScanner:MaxConsecutiveBatches", "2");
                builder.UseSetting("Booking:ExpirationScanner:AdaptiveDrainDelayMs", "0");
            }))
            {
                IReadOnlyList<Guid> seats12 = await _factory.GetAvailableSeatIdsAsync(12);
                foreach (Guid seatId in seats12)
                {
                    using HttpClient client = _factory.CreateAuthorizedClient(Guid.NewGuid());
                    HttpResponseMessage resp = await client.PostAsJsonAsync(
                        "/api/v1/orders",
                        new CreateOrderRequest(EventsDataSeeder.FlagshipEventId, [seatId]));
                    resp.StatusCode.Should().Be(HttpStatusCode.Created);
                }

                _factory.Clock.Advance(TimeSpan.FromMinutes(5) + TimeSpan.FromSeconds(1));

                OrderExpirationScanner scanner = cappedFactory.Services.GetRequiredService<OrderExpirationScanner>();
                int firstCycleDrained = await scanner.RunSweepCycleAsync(CancellationToken.None);

                firstCycleDrained.Should().Be(10);

                await using AsyncServiceScope scope = cappedFactory.Services.CreateAsyncScope();
                BookingDbContext db = scope.ServiceProvider.GetRequiredService<BookingDbContext>();
                (await db.Orders.CountAsync(o => o.EventId == EventsDataSeeder.FlagshipEventId && o.Status == OrderStatus.Expired)).Should().Be(10);
                (await db.Orders.CountAsync(o => o.EventId == EventsDataSeeder.FlagshipEventId && o.Status == OrderStatus.Pending)).Should().Be(2);

                // Second sweep cycle drains the remaining 2
                int secondCycleDrained = await scanner.RunSweepCycleAsync(CancellationToken.None);
                secondCycleDrained.Should().Be(2);
                (await db.Orders.CountAsync(o => o.EventId == EventsDataSeeder.FlagshipEventId && o.Status == OrderStatus.Pending)).Should().Be(0);
            }
        }
        finally
        {
            await _factory.ResetFlagshipInventoryAsync();
        }
    }
}
