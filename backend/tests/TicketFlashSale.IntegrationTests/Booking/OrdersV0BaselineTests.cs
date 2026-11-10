using System.Collections.Concurrent;
using System.Diagnostics.Metrics;
using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TicketFlashSale.Modules.Booking;
using TicketFlashSale.Modules.Booking.Contracts;
using TicketFlashSale.Modules.Booking.Data;
using TicketFlashSale.Modules.Booking.Data.Entities;
using TicketFlashSale.Modules.Booking.Services;
using TicketFlashSale.Modules.Events;

namespace TicketFlashSale.IntegrationTests.Booking;

[Collection(BookingOrdersCollectionDefinition.Name)]
public sealed class OrdersV0BaselineTests(BookingOrdersFixture fixture)
{
    [Fact]
    public async Task CreateOrder_V0PessimisticLock_WithFastFailDisabled_ShouldAllowOneWinnerAndRecordLockOrCasMetrics() =>
        await RunContentionNoFastFailTestAsync(fixture.V0PessimisticNoFastFail, "pessimistic_lock");

    [Fact]
    public async Task CreateOrder_V1aAtomicCas_WithFastFailDisabled_ShouldAllowOneWinnerAndRecordLockOrCasMetrics() =>
        await RunContentionNoFastFailTestAsync(fixture.V1aAtomicCasNoFastFail, "atomic_cas");

    [Fact]
    public async Task CreateOrder_WithFastFailEnabled_WhenSeatAlreadyHeld_ShouldRecordFastFailConflictWithoutDbHold()
    {
        AtomicCasOrdersWebAppFactory factory = fixture.AtomicCas;
        try
        {
            IReadOnlyList<Guid> seats = await factory.GetAvailableSeatIdsAsync(1);
            Guid targetSeatId = seats[0];

            using HttpClient holderClient = factory.CreateAuthorizedClient(Guid.NewGuid());
            using HttpClient contenderClient = factory.CreateAuthorizedClient(Guid.NewGuid());

            HttpResponseMessage holdResponse = await holderClient.PostAsJsonAsync(
                "/api/v1/orders",
                new CreateOrderRequest(EventsModule.FlagshipEventId, [targetSeatId]));
            holdResponse.StatusCode.Should().Be(HttpStatusCode.Created);

            using BookingMetricsCapture metricsCapture = new();

            HttpResponseMessage conflictResponse = await contenderClient.PostAsJsonAsync(
                "/api/v1/orders",
                new CreateOrderRequest(EventsModule.FlagshipEventId, [targetSeatId]));

            conflictResponse.StatusCode.Should().Be(HttpStatusCode.Conflict);
            (await OrdersWebAppFactory.ReadProblemCodeAsync(conflictResponse)).Should().Be("Seat.Conflict");

            metricsCapture.Conflicts.Should().ContainSingle(c =>
                c.Strategy == "atomic_cas" && c.Reason == BookingMetrics.ConflictReasonFastFail && c.Value == 1);
            metricsCapture.Durations.Should().BeEmpty();
        }
        finally
        {
            await factory.ResetFlagshipInventoryAsync();
        }
    }

    [Fact]
    public async Task ResetAllBookingInventoriesAsync_ShouldResetAllOnSaleEventsAndPreserveHistoricalEvents()
    {
        AtomicCasOrdersWebAppFactory factory = fixture.AtomicCas;
        try
        {
            Guid[] historicalEventIds;
            Dictionary<Guid, (int SoldSeats, int Orders, int OrderItems, int Tickets)> historicalBaseline = [];

            await using (AsyncServiceScope setupScope = factory.Services.CreateAsyncScope())
            {
                BookingDbContext db = setupScope.ServiceProvider.GetRequiredService<BookingDbContext>();
                historicalEventIds = await db.EventSaleWindows
                    .AsNoTracking()
                    .Where(w => w.Status == SaleWindowStatus.SoldOut || w.Status == SaleWindowStatus.Ended)
                    .Select(w => w.EventId)
                    .ToArrayAsync();

                historicalEventIds.Should().NotBeEmpty();

                foreach (Guid historicalEventId in historicalEventIds)
                {
                    int soldSeats = await db.EventSeats.CountAsync(es => es.EventId == historicalEventId && es.Status == EventSeatStatus.Sold);
                    int orders = await db.Orders.CountAsync(o => o.EventId == historicalEventId);
                    int orderItems = await db.OrderItems.CountAsync(oi => oi.Order.EventId == historicalEventId);
                    int tickets = await db.Tickets.CountAsync(t => t.Order.EventId == historicalEventId);

                    soldSeats.Should().BeGreaterThan(0);
                    orders.Should().BeGreaterThan(0);
                    orderItems.Should().BeGreaterThan(0);
                    tickets.Should().BeGreaterThan(0);

                    historicalBaseline[historicalEventId] = (soldSeats, orders, orderItems, tickets);
                }
            }

            IReadOnlyList<Guid> flagshipSeats = await factory.GetAvailableSeatIdsForEventAsync(EventsModule.FlagshipEventId, 1);
            IReadOnlyList<Guid> concertSeats = await factory.GetAvailableSeatIdsForEventAsync(EventsModule.SupernovaConcertEventId, 1);
            flagshipSeats.Should().ContainSingle();
            concertSeats.Should().ContainSingle();

            using HttpClient user1 = factory.CreateAuthorizedClient(Guid.NewGuid());
            using HttpClient user2 = factory.CreateAuthorizedClient(Guid.NewGuid());

            HttpResponseMessage resp1 = await user1.PostAsJsonAsync(
                "/api/v1/orders",
                new CreateOrderRequest(EventsModule.FlagshipEventId, [flagshipSeats[0]]));
            resp1.StatusCode.Should().Be(HttpStatusCode.Created);

            HttpResponseMessage resp2 = await user2.PostAsJsonAsync(
                "/api/v1/orders",
                new CreateOrderRequest(EventsModule.SupernovaConcertEventId, [concertSeats[0]]));
            resp2.StatusCode.Should().Be(HttpStatusCode.Created);

            int resetSeatCount = await factory.Services.ResetAllBookingInventoriesAsync();
            resetSeatCount.Should().Be(2);

            await using AsyncServiceScope verifyScope = factory.Services.CreateAsyncScope();
            BookingDbContext verifyDb = verifyScope.ServiceProvider.GetRequiredService<BookingDbContext>();

            Guid[] onSaleEventIds = await verifyDb.EventSaleWindows
                .AsNoTracking()
                .Where(w => w.Status == SaleWindowStatus.OnSale)
                .Select(w => w.EventId)
                .ToArrayAsync();

            (await verifyDb.EventSeats.CountAsync(es => onSaleEventIds.Contains(es.EventId) && es.Status != EventSeatStatus.Available))
                .Should().Be(0);
            (await verifyDb.Orders.CountAsync(o => onSaleEventIds.Contains(o.EventId))).Should().Be(0);
            (await verifyDb.OrderItems.CountAsync(oi => onSaleEventIds.Contains(oi.Order.EventId))).Should().Be(0);
            (await verifyDb.Tickets.CountAsync(t => onSaleEventIds.Contains(t.Order.EventId))).Should().Be(0);

            foreach ((Guid historicalEventId, var expected) in historicalBaseline)
            {
                (await verifyDb.EventSeats.CountAsync(es => es.EventId == historicalEventId && es.Status == EventSeatStatus.Sold))
                    .Should().Be(expected.SoldSeats);
                (await verifyDb.Orders.CountAsync(o => o.EventId == historicalEventId))
                    .Should().Be(expected.Orders);
                (await verifyDb.OrderItems.CountAsync(oi => oi.Order.EventId == historicalEventId))
                    .Should().Be(expected.OrderItems);
                (await verifyDb.Tickets.CountAsync(t => t.Order.EventId == historicalEventId))
                    .Should().Be(expected.Tickets);
            }
        }
        finally
        {
            await factory.Services.ResetAllBookingInventoriesAsync();
        }
    }

    private static async Task RunContentionNoFastFailTestAsync(OrdersWebAppFactory factory, string expectedStrategy)
    {
        try
        {
            IReadOnlyList<Guid> seats = await factory.GetAvailableSeatIdsAsync(1);
            Guid hotSeatId = seats[0];
            const int totalRequests = 60;

            HttpClient[] clients = [.. Enumerable.Range(0, totalRequests)
                .Select(_ => factory.CreateAuthorizedClient(Guid.NewGuid()))];

            try
            {
                using BookingMetricsCapture metricsCapture = new();
                using Barrier startBarrier = new(totalRequests);
                CreateOrderRequest payload = new(EventsModule.FlagshipEventId, [hotSeatId]);

                Task<HttpResponseMessage>[] tasks = [.. clients
                    .Select(client => Task.Run(async () =>
                    {
                        startBarrier.SignalAndWait(TimeSpan.FromSeconds(10));
                        return await client.PostAsJsonAsync("/api/v1/orders", payload);
                    }))];

                HttpResponseMessage[] responses = await Task.WhenAll(tasks);

                List<HttpResponseMessage> created = [.. responses.Where(r => r.StatusCode == HttpStatusCode.Created)];
                List<HttpResponseMessage> conflicts = [.. responses.Where(r => r.StatusCode == HttpStatusCode.Conflict)];
                List<HttpResponseMessage> serverErrors = [.. responses.Where(r => (int)r.StatusCode >= 500)];

                serverErrors.Should().BeEmpty();
                created.Should().HaveCount(1);
                conflicts.Should().HaveCount(totalRequests - 1);

                foreach (HttpResponseMessage conflict in conflicts)
                {
                    (await OrdersWebAppFactory.ReadProblemCodeAsync(conflict)).Should().Be("Seat.Conflict");
                }

                await using AsyncServiceScope scope = factory.Services.CreateAsyncScope();
                BookingDbContext db = scope.ServiceProvider.GetRequiredService<BookingDbContext>();

                (await db.Orders.CountAsync(o => o.EventId == EventsModule.FlagshipEventId)).Should().Be(1);
                (await db.OrderItems.CountAsync(oi => oi.EventSeatId == hotSeatId)).Should().Be(1);
                (await db.EventSeats.CountAsync(es => es.Id == hotSeatId && es.Status == EventSeatStatus.Held)).Should().Be(1);

                metricsCapture.Conflicts.Count(c =>
                    c.Strategy == expectedStrategy && c.Reason == BookingMetrics.ConflictReasonLockOrCas)
                    .Should().Be(totalRequests - 1);
                metricsCapture.Conflicts.Count(c =>
                    c.Strategy == expectedStrategy && c.Reason == BookingMetrics.ConflictReasonFastFail)
                    .Should().Be(0);

                metricsCapture.Durations.Count(d =>
                    d.Strategy == expectedStrategy && d.Result == BookingMetrics.HoldResultSuccess)
                    .Should().Be(1);
                metricsCapture.Durations.Count(d =>
                    d.Strategy == expectedStrategy && d.Result == BookingMetrics.HoldResultConflict)
                    .Should().Be(totalRequests - 1);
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
            await factory.ResetFlagshipInventoryAsync();
        }
    }

    private sealed class BookingMetricsCapture : IDisposable
    {
        private readonly MeterListener _listener = new();

        public ConcurrentBag<(string Strategy, string Reason, long Value)> Conflicts { get; } = [];
        public ConcurrentBag<(string Strategy, string Result, double Value)> Durations { get; } = [];

        public BookingMetricsCapture()
        {
            _listener.InstrumentPublished = (instrument, listener) =>
            {
                if (instrument.Meter.Name == BookingModule.MeterName)
                {
                    listener.EnableMeasurementEvents(instrument);
                }
            };

            _listener.SetMeasurementEventCallback<long>((instrument, measurement, tags, _) =>
            {
                if (instrument.Name == BookingMetrics.OrderHoldConflictInstrumentName)
                {
                    string strategy = GetTagValue(tags, "strategy");
                    string reason = GetTagValue(tags, "reason");
                    Conflicts.Add((strategy, reason, measurement));
                }
            });

            _listener.SetMeasurementEventCallback<double>((instrument, measurement, tags, _) =>
            {
                if (instrument.Name == BookingMetrics.SeatHoldDurationInstrumentName)
                {
                    string strategy = GetTagValue(tags, "strategy");
                    string result = GetTagValue(tags, "result");
                    Durations.Add((strategy, result, measurement));
                }
            });

            _listener.Start();
        }

        private static string GetTagValue(ReadOnlySpan<KeyValuePair<string, object?>> tags, string key)
        {
            foreach (ref readonly KeyValuePair<string, object?> tag in tags)
            {
                if (tag.Key == key)
                {
                    return tag.Value?.ToString() ?? string.Empty;
                }
            }

            return string.Empty;
        }

        public void Dispose() => _listener.Dispose();
    }
}
