using System.Net;
using System.Net.Http.Json;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TicketFlashSale.IntegrationTests.Booking;
using TicketFlashSale.Modules.Booking.Contracts;
using TicketFlashSale.Modules.Booking.Data;
using TicketFlashSale.Modules.Booking.Data.Entities;
using TicketFlashSale.Modules.Booking.Features.ConfirmOrder;
using TicketFlashSale.Modules.Events.Data;
using TicketFlashSale.Modules.Payments.Contracts;
using TicketFlashSale.Modules.Payments.Data;

namespace TicketFlashSale.IntegrationTests.Payments;

[Collection(BookingOrdersCollectionDefinition.Name)]
public sealed class PaymentsRaceConditionTests(BookingOrdersFixture fixture)
{
    private readonly AtomicCasOrdersWebAppFactory _factory = fixture.AtomicCas;

    [Fact]
    public async Task ConfirmOrder_AfterExpiryAndInlineCasReclaim_ShouldMarkOrderARefundRequiredPreserveUserBSeatAndReleaseUnclaimedSeat()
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

            // 1. User A creates Order A [S1, S2]
            OrderDetailsDto orderA = (await (await clientA.PostAsJsonAsync(
                "/api/v1/orders",
                new CreateOrderRequest(EventsDataSeeder.FlagshipEventId, [seat1, seat2])))
                .Content.ReadFromJsonAsync<OrderDetailsDto>(OrdersWebAppFactory.JsonOptions))!;

            // 2. Advance clock +5m 1s so Order A's hold expires
            _factory.Clock.Advance(TimeSpan.FromMinutes(5) + TimeSpan.FromSeconds(1));

            // 3. User B reclaims S1 via Inline CAS (Order B)
            HttpResponseMessage orderBResp = await clientB.PostAsJsonAsync(
                "/api/v1/orders",
                new CreateOrderRequest(EventsDataSeeder.FlagshipEventId, [seat1]));
            orderBResp.StatusCode.Should().Be(HttpStatusCode.Created);
            OrderDetailsDto orderB = (await orderBResp.Content.ReadFromJsonAsync<OrderDetailsDto>(OrdersWebAppFactory.JsonOptions))!;

            // 4. Late ConfirmOrderCommand arrives for Order A
            await using (AsyncServiceScope confirmScope = _factory.Services.CreateAsyncScope())
            {
                ISender sender = confirmScope.ServiceProvider.GetRequiredService<ISender>();
                ConfirmOrderResult result = await sender.Send(new ConfirmOrderCommand(orderA.OrderId));
                result.OrderId.Should().Be(orderA.OrderId);
                result.Outcome.Should().Be(ConfirmOrderOutcome.RefundRequired);
                result.OrderStatus.Should().Be(OrderStatus.RefundRequired);

                // Idempotent replay must also return RefundRequired
                ConfirmOrderResult replay = await sender.Send(new ConfirmOrderCommand(orderA.OrderId));
                replay.Outcome.Should().Be(ConfirmOrderOutcome.RefundRequired);
                replay.OrderStatus.Should().Be(OrderStatus.RefundRequired);
            }

            // 5. Verify invariants: Order A = RefundRequired, S1 owned by User B, S2 released to Available, 0 tickets for User A, oversell_count = 0
            await using AsyncServiceScope scope = _factory.Services.CreateAsyncScope();
            BookingDbContext bookingDb = scope.ServiceProvider.GetRequiredService<BookingDbContext>();

            Order dbOrderA = await bookingDb.Orders.AsNoTracking().SingleAsync(o => o.Id == orderA.OrderId);
            dbOrderA.Status.Should().Be(OrderStatus.RefundRequired);

            EventSeat dbSeat1 = await bookingDb.EventSeats.AsNoTracking().SingleAsync(es => es.Id == seat1);
            dbSeat1.Status.Should().Be(EventSeatStatus.Held);
            dbSeat1.OwnerUserId.Should().Be(userB);
            dbSeat1.CurrentOrderId.Should().Be(orderB.OrderId);

            EventSeat dbSeat2 = await bookingDb.EventSeats.AsNoTracking().SingleAsync(es => es.Id == seat2);
            dbSeat2.Status.Should().Be(EventSeatStatus.Available);
            dbSeat2.OwnerUserId.Should().BeNull();
            dbSeat2.HeldUntil.Should().BeNull();
            dbSeat2.CurrentOrderId.Should().BeNull();

            (await bookingDb.Tickets.CountAsync(t => t.OrderId == orderA.OrderId || t.UserId == userA)).Should().Be(0);
            (await bookingDb.EventSeats.CountAsync(es => es.EventId == EventsDataSeeder.FlagshipEventId && es.Status == EventSeatStatus.Sold)).Should().Be(0);
        }
        finally
        {
            await _factory.ResetPaymentsDataAsync();
            await _factory.ResetFlagshipInventoryAsync();
        }
    }

    [Fact]
    public async Task PayOrder_After5MinuteExpiry_ShouldRejectWith409OrderExpiredAndRecordZeroPayment()
    {
        try
        {
            IReadOnlyList<Guid> seats = await _factory.GetAvailableSeatIdsAsync(1);
            Guid userId = Guid.NewGuid();
            using HttpClient client = _factory.CreateAuthorizedClient(userId);

            OrderDetailsDto order = (await (await client.PostAsJsonAsync(
                "/api/v1/orders",
                new CreateOrderRequest(EventsDataSeeder.FlagshipEventId, [seats[0]])))
                .Content.ReadFromJsonAsync<OrderDetailsDto>(OrdersWebAppFactory.JsonOptions))!;

            _factory.Clock.Advance(TimeSpan.FromMinutes(5) + TimeSpan.FromSeconds(1));

            HttpResponseMessage expiredResp = await client.PostAsJsonAsync(
                $"/api/v1/payments/mock/orders/{order.OrderId}/pay",
                new PayOrderRequest(PaymentStatus.Succeeded));
            expiredResp.StatusCode.Should().Be(HttpStatusCode.Conflict);
            (await OrdersWebAppFactory.ReadProblemCodeAsync(expiredResp)).Should().Be("Order.Expired");

            await using AsyncServiceScope scope = _factory.Services.CreateAsyncScope();
            PaymentsDbContext paymentsDb = scope.ServiceProvider.GetRequiredService<PaymentsDbContext>();
            BookingDbContext bookingDb = scope.ServiceProvider.GetRequiredService<BookingDbContext>();

            (await paymentsDb.PaymentTransactions.CountAsync(p => p.OrderId == order.OrderId)).Should().Be(0);
            (await bookingDb.Tickets.CountAsync(t => t.OrderId == order.OrderId)).Should().Be(0);
        }
        finally
        {
            await _factory.ResetPaymentsDataAsync();
            await _factory.ResetFlagshipInventoryAsync();
        }
    }

    [Fact]
    public async Task ConfirmOrder_WhenAlreadyRefundedOrMissingOrderItems_ShouldReturnAlreadyRefundedAndThrowOnEmptyItems()
    {
        try
        {
            IReadOnlyList<Guid> seats = await _factory.GetAvailableSeatIdsAsync(1);
            Guid userId = Guid.NewGuid();
            using HttpClient client = _factory.CreateAuthorizedClient(userId);

            OrderDetailsDto order = (await (await client.PostAsJsonAsync(
                "/api/v1/orders",
                new CreateOrderRequest(EventsDataSeeder.FlagshipEventId, [seats[0]])))
                .Content.ReadFromJsonAsync<OrderDetailsDto>(OrdersWebAppFactory.JsonOptions))!;

            await using AsyncServiceScope scope = _factory.Services.CreateAsyncScope();
            BookingDbContext bookingDb = scope.ServiceProvider.GetRequiredService<BookingDbContext>();
            ISender sender = scope.ServiceProvider.GetRequiredService<ISender>();

            // 1. Order in Refunded status -> AlreadyRefunded
            await bookingDb.Orders
                .Where(o => o.Id == order.OrderId)
                .ExecuteUpdateAsync(s => s.SetProperty(o => o.Status, OrderStatus.Refunded));

            ConfirmOrderResult refundedResult = await sender.Send(new ConfirmOrderCommand(order.OrderId));
            refundedResult.Outcome.Should().Be(ConfirmOrderOutcome.AlreadyRefunded);
            refundedResult.OrderStatus.Should().Be(OrderStatus.Refunded);

            // 2. Pending order with 0 OrderItems -> throws InvalidOperationException
            Order emptyOrder = new(
                Guid.NewGuid(),
                EventsDataSeeder.FlagshipEventId,
                0m,
                "USD",
                _factory.Clock.GetUtcNow().AddMinutes(5));
            bookingDb.Orders.Add(emptyOrder);
            await bookingDb.SaveChangesAsync();

            Func<Task> act = async () => await sender.Send(new ConfirmOrderCommand(emptyOrder.Id));
            await act.Should().ThrowAsync<InvalidOperationException>()
                .WithMessage("*no order items*");
        }
        finally
        {
            await _factory.ResetPaymentsDataAsync();
            await _factory.ResetFlagshipInventoryAsync();
        }
    }
}
