using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using TicketFlashSale.Modules.Booking.Contracts;
using TicketFlashSale.Modules.Booking.Data;
using TicketFlashSale.Modules.Booking.Data.Entities;
using TicketFlashSale.Modules.Events.Data;

namespace TicketFlashSale.IntegrationTests.Booking;

[Collection(BookingOrdersCollectionDefinition.Name)]
public sealed class AtomicCasConcurrencyTests(BookingOrdersFixture fixture)
{
    private readonly AtomicCasOrdersWebAppFactory _factory = fixture.AtomicCas;
    [Fact]
    public async Task CreateOrder_ConcurrencySpike120RequestsOnHotSeat_ShouldAllowExactlyOneWinnerAndZeroOversell()
    {
        try
        {
            IReadOnlyList<Guid> seats = await _factory.GetAvailableSeatIdsAsync(1);
            Guid hotSeatId = seats[0];
            const int totalRequests = 120;

            HttpClient[] clients = Enumerable.Range(0, totalRequests)
                .Select(_ => _factory.CreateAuthorizedClient(Guid.NewGuid()))
                .ToArray();

            try
            {
                using Barrier startBarrier = new(totalRequests);
                CreateOrderRequest payload = new(EventsDataSeeder.FlagshipEventId, [hotSeatId]);

                Task<HttpResponseMessage>[] tasks = clients
                    .Select(client => Task.Run(async () =>
                    {
                        startBarrier.SignalAndWait(TimeSpan.FromSeconds(10));
                        return await client.PostAsJsonAsync("/api/v1/orders", payload);
                    }))
                    .ToArray();

                HttpResponseMessage[] responses = await Task.WhenAll(tasks);

                List<HttpResponseMessage> created = responses.Where(r => r.StatusCode == HttpStatusCode.Created).ToList();
                List<HttpResponseMessage> conflicts = responses.Where(r => r.StatusCode == HttpStatusCode.Conflict).ToList();
                List<HttpResponseMessage> serverErrors = responses.Where(r => (int)r.StatusCode >= 500).ToList();

                serverErrors.Should().BeEmpty();
                created.Should().HaveCount(1);
                conflicts.Should().HaveCount(totalRequests - 1);

                foreach (HttpResponseMessage conflict in conflicts)
                {
                    (await OrdersWebAppFactory.ReadProblemCodeAsync(conflict)).Should().Be("Seat.Conflict");
                }

                OrderDetailsDto? winner = await created[0].Content.ReadFromJsonAsync<OrderDetailsDto>(OrdersWebAppFactory.JsonOptions);
                winner.Should().NotBeNull();

                await using AsyncServiceScope scope = _factory.Services.CreateAsyncScope();
                BookingDbContext db = scope.ServiceProvider.GetRequiredService<BookingDbContext>();

                int orderCount = await db.Orders.CountAsync(o => o.EventId == EventsDataSeeder.FlagshipEventId);
                int orderItemCount = await db.OrderItems.CountAsync(oi => oi.EventSeatId == hotSeatId);
                EventSeat seat = await db.EventSeats.AsNoTracking().SingleAsync(es => es.Id == hotSeatId);

                orderCount.Should().Be(1);
                orderItemCount.Should().Be(1);
                seat.Status.Should().Be(EventSeatStatus.Held);
                seat.CurrentOrderId.Should().Be(winner!.OrderId);
            }
            finally
            {
                foreach (HttpClient client in clients)
                {
                    client.Dispose();
                }
            }
        }
        finally
        {
            await _factory.ResetFlagshipInventoryAsync();
        }
    }

    [Fact]
    public async Task CreateOrder_MultiSeatWithOneAlreadyHeld_ShouldFailAllOrNothing_AndSucceedAcrossSectionsWhenAvailable()
    {
        try
        {
            IReadOnlyList<Guid> multiSectionSeats = await _factory.GetAvailableSeatsAcrossDifferentSectionsAsync(3);
            multiSectionSeats.Should().HaveCount(3);

            Guid seatA = multiSectionSeats[0];
            Guid seatB = multiSectionSeats[1];
            Guid seatC = multiSectionSeats[2];

            Guid holderUserId = Guid.NewGuid();
            Guid contenderUserId = Guid.NewGuid();
            using HttpClient holderClient = _factory.CreateAuthorizedClient(holderUserId);
            using HttpClient contenderClient = _factory.CreateAuthorizedClient(contenderUserId);

            // Hold seatB first
            HttpResponseMessage holdBResp = await holderClient.PostAsJsonAsync(
                "/api/v1/orders",
                new CreateOrderRequest(EventsDataSeeder.FlagshipEventId, [seatB]));
            holdBResp.StatusCode.Should().Be(HttpStatusCode.Created);

            // Contender tries [seatA, seatB] across sections -> must fail 409 and leave seatA Available
            HttpResponseMessage conflictResp = await contenderClient.PostAsJsonAsync(
                "/api/v1/orders",
                new CreateOrderRequest(EventsDataSeeder.FlagshipEventId, [seatA, seatB]));
            conflictResp.StatusCode.Should().Be(HttpStatusCode.Conflict);
            (await OrdersWebAppFactory.ReadProblemCodeAsync(conflictResp)).Should().Be("Seat.Conflict");

            await using (AsyncServiceScope scope = _factory.Services.CreateAsyncScope())
            {
                BookingDbContext db = scope.ServiceProvider.GetRequiredService<BookingDbContext>();
                EventSeat dbSeatA = await db.EventSeats.AsNoTracking().SingleAsync(es => es.Id == seatA);
                dbSeatA.Status.Should().Be(EventSeatStatus.Available);
                dbSeatA.OwnerUserId.Should().BeNull();
                dbSeatA.CurrentOrderId.Should().BeNull();

                int contenderOrders = await db.Orders.CountAsync(o => o.UserId == contenderUserId);
                int contenderItems = await db.OrderItems.CountAsync(oi => oi.Order.UserId == contenderUserId);
                contenderOrders.Should().Be(0);
                contenderItems.Should().Be(0);
            }

            // Contender selects available seats from different sections [seatA, seatC] -> succeeds 201
            HttpResponseMessage multiSectionSuccess = await contenderClient.PostAsJsonAsync(
                "/api/v1/orders",
                new CreateOrderRequest(EventsDataSeeder.FlagshipEventId, [seatA, seatC]));
            multiSectionSuccess.StatusCode.Should().Be(HttpStatusCode.Created);
            OrderDetailsDto? dto = await multiSectionSuccess.Content.ReadFromJsonAsync<OrderDetailsDto>(OrdersWebAppFactory.JsonOptions);
            dto.Should().NotBeNull();
            dto!.Items.Should().HaveCount(2);
            dto.Items.Select(i => i.SectionName).Distinct().Count().Should().Be(2);
        }
        finally
        {
            await _factory.ResetFlagshipInventoryAsync();
        }
    }

    [Fact]
    public async Task CreateOrder_After5MinuteHoldExpiry_ShouldAllowImmediateInlineCasReclaim_AndFreeOriginalUserQuota()
    {
        try
        {
            IReadOnlyList<Guid> seats = await _factory.GetAvailableSeatIdsAsync(8);
            Guid[] firstBatch = [seats[0], seats[1], seats[2], seats[3]];
            Guid[] secondBatch = [seats[4], seats[5], seats[6], seats[7]];

            Guid user1 = Guid.NewGuid();
            Guid user2 = Guid.NewGuid();
            using HttpClient user1Client = _factory.CreateAuthorizedClient(user1);
            using HttpClient user2Client = _factory.CreateAuthorizedClient(user2);

            // User1 takes 4 seats (full quota)
            HttpResponseMessage firstOrderResp = await user1Client.PostAsJsonAsync(
                "/api/v1/orders",
                new CreateOrderRequest(EventsDataSeeder.FlagshipEventId, firstBatch));
            firstOrderResp.StatusCode.Should().Be(HttpStatusCode.Created);

            // User1 cannot take a 5th seat while first 4 are active
            HttpResponseMessage quotaResp = await user1Client.PostAsJsonAsync(
                "/api/v1/orders",
                new CreateOrderRequest(EventsDataSeeder.FlagshipEventId, [secondBatch[0]]));
            quotaResp.StatusCode.Should().Be(HttpStatusCode.BadRequest);
            (await OrdersWebAppFactory.ReadProblemCodeAsync(quotaResp)).Should().Be("Order.SeatQuotaExceeded");

            // Advance clock to exact 5-minute expiration boundary (expiresAt <= now)
            _factory.Clock.Advance(TimeSpan.FromMinutes(5));

            // User2 immediately reclaims User1's expired seat via Inline CAS (0 ms lag, no scanner)
            HttpResponseMessage reclaimResp = await user2Client.PostAsJsonAsync(
                "/api/v1/orders",
                new CreateOrderRequest(EventsDataSeeder.FlagshipEventId, [firstBatch[0]]));
            reclaimResp.StatusCode.Should().Be(HttpStatusCode.Created);

            // User1's expired holds no longer count toward quota -> User1 can hold 4 new seats
            HttpResponseMessage user1NewOrderResp = await user1Client.PostAsJsonAsync(
                "/api/v1/orders",
                new CreateOrderRequest(EventsDataSeeder.FlagshipEventId, secondBatch));
            user1NewOrderResp.StatusCode.Should().Be(HttpStatusCode.Created);
        }
        finally
        {
            await _factory.ResetFlagshipInventoryAsync();
        }
    }

    [Fact]
    public async Task CreateOrder_SameUserParallelWriteSkew5x2Seats_ShouldCapAtFourSeatsAndRejectRemainder()
    {
        try
        {
            IReadOnlyList<Guid> seats = await _factory.GetAvailableSeatIdsAsync(10);
            Guid userId = Guid.NewGuid();
            const int requestCount = 5;

            HttpClient[] clients = Enumerable.Range(0, requestCount)
                .Select(_ => _factory.CreateAuthorizedClient(userId))
                .ToArray();

            try
            {
                using Barrier startBarrier = new(requestCount);

                Task<HttpResponseMessage>[] tasks = Enumerable.Range(0, requestCount)
                    .Select(i =>
                    {
                        CreateOrderRequest payload = new(EventsDataSeeder.FlagshipEventId, [seats[i * 2], seats[i * 2 + 1]]);
                        HttpClient client = clients[i];
                        return Task.Run(async () =>
                        {
                            startBarrier.SignalAndWait(TimeSpan.FromSeconds(10));
                            return await client.PostAsJsonAsync("/api/v1/orders", payload);
                        });
                    })
                    .ToArray();

                HttpResponseMessage[] responses = await Task.WhenAll(tasks);

                List<HttpResponseMessage> created = responses.Where(r => r.StatusCode == HttpStatusCode.Created).ToList();
                List<HttpResponseMessage> badRequests = responses.Where(r => r.StatusCode == HttpStatusCode.BadRequest).ToList();
                List<HttpResponseMessage> serverErrors = responses.Where(r => (int)r.StatusCode >= 500).ToList();

                serverErrors.Should().BeEmpty();
                created.Should().HaveCount(2);
                badRequests.Should().HaveCount(3);

                foreach (HttpResponseMessage rejected in badRequests)
                {
                    (await OrdersWebAppFactory.ReadProblemCodeAsync(rejected)).Should().Be("Order.SeatQuotaExceeded");
                }

                await using AsyncServiceScope scope = _factory.Services.CreateAsyncScope();
                BookingDbContext db = scope.ServiceProvider.GetRequiredService<BookingDbContext>();

                int activeHeldSeats = await db.EventSeats.CountAsync(es =>
                    es.EventId == EventsDataSeeder.FlagshipEventId &&
                    es.OwnerUserId == userId &&
                    es.Status == EventSeatStatus.Held);

                activeHeldSeats.Should().Be(4);
            }
            finally
            {
                foreach (HttpClient client in clients)
                {
                    client.Dispose();
                }
            }
        }
        finally
        {
            await _factory.ResetFlagshipInventoryAsync();
        }
    }

    [Fact]
    public async Task CreateOrder_OppositeSeatOrderConcurrentRequests_WithDeterministicOrdering_ShouldHaveZeroDeadlocks()
    {
        try
        {
            const int rounds = 20;
            IReadOnlyList<Guid> seats = await _factory.GetAvailableSeatIdsAsync(rounds * 2);

            for (int round = 0; round < rounds; round++)
            {
                Guid seatA = seats[round * 2];
                Guid seatB = seats[round * 2 + 1];

                using HttpClient client1 = _factory.CreateAuthorizedClient(Guid.NewGuid());
                using HttpClient client2 = _factory.CreateAuthorizedClient(Guid.NewGuid());
                using Barrier startBarrier = new(2);

                Task<HttpResponseMessage> task1 = Task.Run(async () =>
                {
                    startBarrier.SignalAndWait(TimeSpan.FromSeconds(5));
                    return await client1.PostAsJsonAsync(
                        "/api/v1/orders",
                        new CreateOrderRequest(EventsDataSeeder.FlagshipEventId, [seatA, seatB]));
                });

                Task<HttpResponseMessage> task2 = Task.Run(async () =>
                {
                    startBarrier.SignalAndWait(TimeSpan.FromSeconds(5));
                    return await client2.PostAsJsonAsync(
                        "/api/v1/orders",
                        new CreateOrderRequest(EventsDataSeeder.FlagshipEventId, [seatB, seatA]));
                });

                HttpResponseMessage[] responses = await Task.WhenAll(task1, task2);

                responses.Should().NotContain(r => (int)r.StatusCode >= 500);
                responses.Count(r => r.StatusCode == HttpStatusCode.Created).Should().Be(1);
                responses.Count(r => r.StatusCode == HttpStatusCode.Conflict).Should().Be(1);
            }
        }
        finally
        {
            await _factory.ResetFlagshipInventoryAsync();
        }
    }
}

[Collection(BookingOrdersCollectionDefinition.Name)]
public sealed class PessimisticLockConcurrencyTests(BookingOrdersFixture fixture)
{
    private readonly PessimisticLockOrdersWebAppFactory _factory = fixture.PessimisticLock;
    [Fact]
    public async Task CreateOrder_PessimisticLock_ConcurrencySpike120RequestsOnHotSeat_ShouldAllowExactlyOneWinnerAndZeroOversell()
    {
        try
        {
            IReadOnlyList<Guid> seats = await _factory.GetAvailableSeatIdsAsync(1);
            Guid hotSeatId = seats[0];
            const int totalRequests = 120;

            HttpClient[] clients = Enumerable.Range(0, totalRequests)
                .Select(_ => _factory.CreateAuthorizedClient(Guid.NewGuid()))
                .ToArray();

            try
            {
                using Barrier startBarrier = new(totalRequests);
                CreateOrderRequest payload = new(EventsDataSeeder.FlagshipEventId, [hotSeatId]);

                Task<HttpResponseMessage>[] tasks = clients
                    .Select(client => Task.Run(async () =>
                    {
                        startBarrier.SignalAndWait(TimeSpan.FromSeconds(10));
                        return await client.PostAsJsonAsync("/api/v1/orders", payload);
                    }))
                    .ToArray();

                HttpResponseMessage[] responses = await Task.WhenAll(tasks);

                List<HttpResponseMessage> created = responses.Where(r => r.StatusCode == HttpStatusCode.Created).ToList();
                List<HttpResponseMessage> conflicts = responses.Where(r => r.StatusCode == HttpStatusCode.Conflict).ToList();
                List<HttpResponseMessage> serverErrors = responses.Where(r => (int)r.StatusCode >= 500).ToList();

                serverErrors.Should().BeEmpty();
                created.Should().HaveCount(1);
                conflicts.Should().HaveCount(totalRequests - 1);

                foreach (HttpResponseMessage conflict in conflicts)
                {
                    (await OrdersWebAppFactory.ReadProblemCodeAsync(conflict)).Should().Be("Seat.Conflict");
                }

                await using AsyncServiceScope scope = _factory.Services.CreateAsyncScope();
                BookingDbContext db = scope.ServiceProvider.GetRequiredService<BookingDbContext>();

                (await db.Orders.CountAsync(o => o.EventId == EventsDataSeeder.FlagshipEventId)).Should().Be(1);
                (await db.OrderItems.CountAsync(oi => oi.EventSeatId == hotSeatId)).Should().Be(1);
            }
            finally
            {
                foreach (HttpClient client in clients)
                {
                    client.Dispose();
                }
            }
        }
        finally
        {
            await _factory.ResetFlagshipInventoryAsync();
        }
    }

    [Fact]
    public async Task CreateOrder_PessimisticLock_OppositeSeatOrderConcurrentRequests_WithDeterministicOrdering_ShouldHaveZeroDeadlocks()
    {
        try
        {
            const int rounds = 20;
            IReadOnlyList<Guid> seats = await _factory.GetAvailableSeatIdsAsync(rounds * 2);

            for (int round = 0; round < rounds; round++)
            {
                Guid seatA = seats[round * 2];
                Guid seatB = seats[round * 2 + 1];

                using HttpClient client1 = _factory.CreateAuthorizedClient(Guid.NewGuid());
                using HttpClient client2 = _factory.CreateAuthorizedClient(Guid.NewGuid());
                using Barrier startBarrier = new(2);

                Task<HttpResponseMessage> task1 = Task.Run(async () =>
                {
                    startBarrier.SignalAndWait(TimeSpan.FromSeconds(5));
                    return await client1.PostAsJsonAsync(
                        "/api/v1/orders",
                        new CreateOrderRequest(EventsDataSeeder.FlagshipEventId, [seatA, seatB]));
                });

                Task<HttpResponseMessage> task2 = Task.Run(async () =>
                {
                    startBarrier.SignalAndWait(TimeSpan.FromSeconds(5));
                    return await client2.PostAsJsonAsync(
                        "/api/v1/orders",
                        new CreateOrderRequest(EventsDataSeeder.FlagshipEventId, [seatB, seatA]));
                });

                HttpResponseMessage[] responses = await Task.WhenAll(task1, task2);

                responses.Should().NotContain(r => (int)r.StatusCode >= 500);
                responses.Count(r => r.StatusCode == HttpStatusCode.Created).Should().Be(1);
                responses.Count(r => r.StatusCode == HttpStatusCode.Conflict).Should().Be(1);
            }
        }
        finally
        {
            await _factory.ResetFlagshipInventoryAsync();
        }
    }
}

[Collection(BookingOrdersCollectionDefinition.Name)]
public sealed class DeadlockReproductionTests(BookingOrdersFixture fixture)
{
    private readonly UnorderedPessimisticLockOrdersWebAppFactory _factory = fixture.UnorderedPessimisticLock;
    [Fact]
    public async Task CreateOrder_OppositeSeatOrderConcurrentRequests_WithoutDeterministicOrdering_ShouldTriggerPostgresDeadlock40P01()
    {
        try
        {
            IReadOnlyList<Guid> seats = await _factory.GetAvailableSeatIdsAsync(2);
            Guid seatA = seats[0];
            Guid seatB = seats[1];

            using HttpClient client1 = _factory.CreateAuthorizedClient(Guid.NewGuid());
            using HttpClient client2 = _factory.CreateAuthorizedClient(Guid.NewGuid());

            _factory.Interceptor.Arm(participants: 2);

            Task<HttpResponseMessage> task1 = client1.PostAsJsonAsync(
                "/api/v1/orders",
                new CreateOrderRequest(EventsDataSeeder.FlagshipEventId, [seatA, seatB]));
            Task<HttpResponseMessage> task2 = client2.PostAsJsonAsync(
                "/api/v1/orders",
                new CreateOrderRequest(EventsDataSeeder.FlagshipEventId, [seatB, seatA]));

            HttpResponseMessage[] responses = await Task.WhenAll(task1, task2);

            _factory.Interceptor.CapturedSqlStates.Should().Contain(PostgresErrorCodes.DeadlockDetected);
            responses.Count(r => r.StatusCode == HttpStatusCode.Created).Should().Be(1);
            responses.Count(r => r.StatusCode == HttpStatusCode.InternalServerError).Should().Be(1);
        }
        finally
        {
            _factory.Interceptor.Disarm();
            await _factory.ResetFlagshipInventoryAsync();
        }
    }
}

[Collection(BookingOrdersCollectionDefinition.Name)]
public sealed class InTransactionAllOrNothingTests(BookingOrdersFixture fixture)
{
    private readonly InterceptedAtomicCasOrdersWebAppFactory _factory = fixture.InterceptedAtomicCas;
    [Fact]
    public async Task CreateOrder_WhenSecondSeatFailsCasMidTransaction_ShouldRollbackFirstSeatAndInsertNoOrder()
    {
        try
        {
            IReadOnlyList<Guid> seats = await _factory.GetAvailableSeatIdsAsync(2);
            Guid seatA = seats[0]; // lower Guid, locked 1st due to OrderBy(id)
            Guid seatB = seats[1]; // higher Guid, locked 2nd

            Guid user1 = Guid.NewGuid();
            Guid user2 = Guid.NewGuid();
            using HttpClient client1 = _factory.CreateAuthorizedClient(user1);
            using HttpClient client2 = _factory.CreateAuthorizedClient(user2);

            _factory.Interceptor.ArmAfterFirstSeatUpdate(async () =>
            {
                HttpResponseMessage hijackResp = await client2.PostAsJsonAsync(
                    "/api/v1/orders",
                    new CreateOrderRequest(EventsDataSeeder.FlagshipEventId, [seatB]));
                hijackResp.StatusCode.Should().Be(HttpStatusCode.Created);
            });

            HttpResponseMessage resp = await client1.PostAsJsonAsync(
                "/api/v1/orders",
                new CreateOrderRequest(EventsDataSeeder.FlagshipEventId, [seatA, seatB]));

            resp.StatusCode.Should().Be(HttpStatusCode.Conflict);
            (await OrdersWebAppFactory.ReadProblemCodeAsync(resp)).Should().Be("Seat.Conflict");

            await using AsyncServiceScope scope = _factory.Services.CreateAsyncScope();
            BookingDbContext db = scope.ServiceProvider.GetRequiredService<BookingDbContext>();

            EventSeat dbSeatA = await db.EventSeats.AsNoTracking().SingleAsync(es => es.Id == seatA);
            dbSeatA.Status.Should().Be(EventSeatStatus.Available);
            dbSeatA.OwnerUserId.Should().BeNull();
            dbSeatA.HeldUntil.Should().BeNull();
            dbSeatA.CurrentOrderId.Should().BeNull();

            EventSeat dbSeatB = await db.EventSeats.AsNoTracking().SingleAsync(es => es.Id == seatB);
            dbSeatB.Status.Should().Be(EventSeatStatus.Held);
            dbSeatB.OwnerUserId.Should().Be(user2);

            (await db.Orders.CountAsync(o => o.UserId == user1)).Should().Be(0);
            (await db.OrderItems.CountAsync(oi => oi.Order.UserId == user1)).Should().Be(0);
        }
        finally
        {
            _factory.Interceptor.Disarm();
            await _factory.ResetFlagshipInventoryAsync();
        }
    }
}
