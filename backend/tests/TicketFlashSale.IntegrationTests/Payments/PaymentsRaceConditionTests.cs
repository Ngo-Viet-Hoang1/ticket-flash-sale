using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TicketFlashSale.IntegrationTests.Booking;
using TicketFlashSale.Modules.Booking.Contracts;
using TicketFlashSale.Modules.Booking.Data;
using TicketFlashSale.Modules.Booking.Data.Entities;
using TicketFlashSale.Modules.Events.Data;
using TicketFlashSale.Modules.Payments.Contracts;
using TicketFlashSale.Modules.Payments.Data;
using TicketFlashSale.Modules.Payments.Data.Entities;

namespace TicketFlashSale.IntegrationTests.Payments;

[Collection(BookingOrdersCollectionDefinition.Name)]
public sealed class PaymentsRaceConditionTests(BookingOrdersFixture fixture)
{
    private readonly AtomicCasOrdersWebAppFactory _factory = fixture.AtomicCas;

    [Fact]
    public async Task LateWebhookAfterExpiryAndInlineCasReclaim_ShouldMarkOrderARefundRequiredPreserveUserBSeatAndReleaseUnclaimedSeat()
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
            using HttpClient anonymousClient = _factory.CreateClient(new WebApplicationFactoryClientOptions
            {
                BaseAddress = new Uri("https://localhost"),
                HandleCookies = false
            });

            // 1. User A creates Order A [S1, S2] + initiates checkout
            OrderDetailsDto orderA = (await (await clientA.PostAsJsonAsync(
                "/api/v1/orders",
                new CreateOrderRequest(EventsDataSeeder.FlagshipEventId, [seat1, seat2])))
                .Content.ReadFromJsonAsync<OrderDetailsDto>(OrdersWebAppFactory.JsonOptions))!;

            PaymentSessionDto paymentA = (await (await clientA.PostAsJsonAsync(
                "/api/v1/payments/checkout",
                new PaymentCheckoutRequest(orderA.OrderId)))
                .Content.ReadFromJsonAsync<PaymentSessionDto>(OrdersWebAppFactory.JsonOptions))!;

            // 2. Advance clock +5m 1s so Order A's hold expires
            _factory.Clock.Advance(TimeSpan.FromMinutes(5) + TimeSpan.FromSeconds(1));

            // 3. User B reclaims S1 via Inline CAS (Order B)
            HttpResponseMessage orderBResp = await clientB.PostAsJsonAsync(
                "/api/v1/orders",
                new CreateOrderRequest(EventsDataSeeder.FlagshipEventId, [seat1]));
            orderBResp.StatusCode.Should().Be(HttpStatusCode.Created);
            OrderDetailsDto orderB = (await orderBResp.Content.ReadFromJsonAsync<OrderDetailsDto>(OrdersWebAppFactory.JsonOptions))!;

            // 4. Late payment.succeeded webhook arrives for Order A
            string lateEventId = $"evt_late_{Guid.CreateVersion7():N}";
            using HttpRequestMessage lateWebhookReq = OrdersWebAppFactory.CreateSignedWebhookRequest(new PaymentWebhookRequest(
                "MockPay",
                lateEventId,
                PaymentWebhookEventTypes.PaymentSucceeded,
                paymentA.PaymentId,
                orderA.OrderId,
                orderA.TotalAmount,
                orderA.Currency,
                FailureReason: null));

            HttpResponseMessage lateWebhookResp = await anonymousClient.SendAsync(lateWebhookReq);
            lateWebhookResp.StatusCode.Should().Be(HttpStatusCode.OK);

            PaymentWebhookResultDto? lateResult = await lateWebhookResp.Content.ReadFromJsonAsync<PaymentWebhookResultDto>(OrdersWebAppFactory.JsonOptions);
            lateResult.Should().NotBeNull();
            lateResult!.PaymentStatus.Should().Be(PaymentStatus.Succeeded);
            lateResult.OrderStatus.Should().Be(nameof(OrderStatus.RefundRequired));
            lateResult.Outcome.Should().Be(WebhookOutcome.RefundRequired);
            lateResult.Duplicate.Should().BeFalse();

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
    public async Task RefundFlow_IdempotentOnRefundRequired_AndRejectsPendingOrPaidWith409NotRefundable()
    {
        try
        {
            IReadOnlyList<Guid> seats = await _factory.GetAvailableSeatIdsAsync(3);
            Guid userA = Guid.NewGuid();
            using HttpClient clientA = _factory.CreateAuthorizedClient(userA);
            using HttpClient anonymousClient = _factory.CreateClient(new WebApplicationFactoryClientOptions
            {
                BaseAddress = new Uri("https://localhost"),
                HandleCookies = false
            });

            // 1. Create Order A and drive it to RefundRequired via late webhook
            OrderDetailsDto orderA = (await (await clientA.PostAsJsonAsync(
                "/api/v1/orders",
                new CreateOrderRequest(EventsDataSeeder.FlagshipEventId, [seats[0]])))
                .Content.ReadFromJsonAsync<OrderDetailsDto>(OrdersWebAppFactory.JsonOptions))!;

            PaymentSessionDto paymentA = (await (await clientA.PostAsJsonAsync(
                "/api/v1/payments/checkout",
                new PaymentCheckoutRequest(orderA.OrderId)))
                .Content.ReadFromJsonAsync<PaymentSessionDto>(OrdersWebAppFactory.JsonOptions))!;

            _factory.Clock.Advance(TimeSpan.FromMinutes(5) + TimeSpan.FromSeconds(1));

            using (HttpRequestMessage lateWebhookReq = OrdersWebAppFactory.CreateSignedWebhookRequest(new PaymentWebhookRequest(
                "MockPay",
                $"evt_refund_setup_{Guid.CreateVersion7():N}",
                PaymentWebhookEventTypes.PaymentSucceeded,
                paymentA.PaymentId,
                orderA.OrderId,
                orderA.TotalAmount,
                orderA.Currency,
                FailureReason: null)))
            {
                HttpResponseMessage lateResp = await anonymousClient.SendAsync(lateWebhookReq);
                lateResp.StatusCode.Should().Be(HttpStatusCode.OK);
            }

            // 2. First refund call -> 200 OK, Order = Refunded, Payment = Refunded, 1 refund row + Succeeded -> Refunded history
            HttpResponseMessage refundResp1 = await clientA.PostAsJsonAsync(
                $"/api/v1/payments/orders/{orderA.OrderId}/refund",
                new RefundOrderRequest("Late payment after hold expiry"));
            refundResp1.StatusCode.Should().Be(HttpStatusCode.OK);

            RefundDto? refund1 = await refundResp1.Content.ReadFromJsonAsync<RefundDto>(OrdersWebAppFactory.JsonOptions);
            refund1.Should().NotBeNull();
            refund1!.RefundId.Should().NotBeEmpty();
            refund1.OrderId.Should().Be(orderA.OrderId);
            refund1.PaymentId.Should().Be(paymentA.PaymentId);
            refund1.Amount.Should().Be(orderA.TotalAmount);
            refund1.Status.Should().Be("Succeeded");

            // 3. Second refund call -> 200 OK returning the exact same RefundId without duplicate rows
            HttpResponseMessage refundResp2 = await clientA.PostAsJsonAsync(
                $"/api/v1/payments/orders/{orderA.OrderId}/refund",
                new RefundOrderRequest("Duplicate retry"));
            refundResp2.StatusCode.Should().Be(HttpStatusCode.OK);

            RefundDto? refund2 = await refundResp2.Content.ReadFromJsonAsync<RefundDto>(OrdersWebAppFactory.JsonOptions);
            refund2.Should().NotBeNull();
            refund2!.RefundId.Should().Be(refund1.RefundId);

            await using (AsyncServiceScope scope = _factory.Services.CreateAsyncScope())
            {
                BookingDbContext bookingDb = scope.ServiceProvider.GetRequiredService<BookingDbContext>();
                PaymentsDbContext paymentsDb = scope.ServiceProvider.GetRequiredService<PaymentsDbContext>();

                Order dbOrderA = await bookingDb.Orders.AsNoTracking().SingleAsync(o => o.Id == orderA.OrderId);
                dbOrderA.Status.Should().Be(OrderStatus.Refunded);
                dbOrderA.UpdatedAt.Should().NotBeNull();

                PaymentTransaction dbPaymentA = await paymentsDb.PaymentTransactions.AsNoTracking().SingleAsync(p => p.Id == paymentA.PaymentId);
                dbPaymentA.Status.Should().Be(PaymentStatus.Refunded);

                (await paymentsDb.Refunds.CountAsync(r => r.OrderId == orderA.OrderId)).Should().Be(1);
            }

            // 4. Calling refund on Pending or Paid order -> 409 Order.NotRefundable
            OrderDetailsDto pendingOrder = (await (await clientA.PostAsJsonAsync(
                "/api/v1/orders",
                new CreateOrderRequest(EventsDataSeeder.FlagshipEventId, [seats[1]])))
                .Content.ReadFromJsonAsync<OrderDetailsDto>(OrdersWebAppFactory.JsonOptions))!;

            HttpResponseMessage pendingRefundResp = await clientA.PostAsJsonAsync(
                $"/api/v1/payments/orders/{pendingOrder.OrderId}/refund",
                new RefundOrderRequest("Should fail on Pending"));
            pendingRefundResp.StatusCode.Should().Be(HttpStatusCode.Conflict);
            (await OrdersWebAppFactory.ReadProblemCodeAsync(pendingRefundResp)).Should().Be("Order.NotRefundable");

            PaymentSessionDto paidSession = (await (await clientA.PostAsJsonAsync(
                "/api/v1/payments/checkout",
                new PaymentCheckoutRequest(pendingOrder.OrderId)))
                .Content.ReadFromJsonAsync<PaymentSessionDto>(OrdersWebAppFactory.JsonOptions))!;

            HttpResponseMessage simResp = await clientA.PostAsJsonAsync(
                $"/api/v1/payments/{paidSession.PaymentId}/simulate",
                new SimulatePaymentRequest(SimulatedPaymentOutcome.Succeeded, FailureReason: null, ProviderEventId: null));
            simResp.StatusCode.Should().Be(HttpStatusCode.OK);

            HttpResponseMessage paidRefundResp = await clientA.PostAsJsonAsync(
                $"/api/v1/payments/orders/{pendingOrder.OrderId}/refund",
                new RefundOrderRequest("Should fail on Paid"));
            paidRefundResp.StatusCode.Should().Be(HttpStatusCode.Conflict);
            (await OrdersWebAppFactory.ReadProblemCodeAsync(paidRefundResp)).Should().Be("Order.NotRefundable");
        }
        finally
        {
            await _factory.ResetPaymentsDataAsync();
            await _factory.ResetFlagshipInventoryAsync();
        }
    }

    [Fact]
    public async Task SimulateLatePayment_OnExpiredOrderWithNoPriorCheckout_ShouldTransitionToRefundRequiredAndRejectActiveOrder()
    {
        try
        {
            IReadOnlyList<Guid> seats = await _factory.GetAvailableSeatIdsAsync(2);
            Guid userId = Guid.NewGuid();
            using HttpClient client = _factory.CreateAuthorizedClient(userId);

            // 1. Active Pending order -> simulate-late must fail with 409 Order.NotPayable
            OrderDetailsDto order = (await (await client.PostAsJsonAsync(
                "/api/v1/orders",
                new CreateOrderRequest(EventsDataSeeder.FlagshipEventId, [seats[0]])))
                .Content.ReadFromJsonAsync<OrderDetailsDto>(OrdersWebAppFactory.JsonOptions))!;

            HttpResponseMessage earlyResp = await client.PostAsync(
                $"/api/v1/payments/orders/{order.OrderId}/simulate-late", null);
            earlyResp.StatusCode.Should().Be(HttpStatusCode.Conflict);
            (await OrdersWebAppFactory.ReadProblemCodeAsync(earlyResp)).Should().Be("Order.NotPayable");

            // 2. Advance past 5m hold with zero prior checkout transactions -> simulate-late triggers RefundRequired -> Refunded
            _factory.Clock.Advance(TimeSpan.FromMinutes(5) + TimeSpan.FromSeconds(2));

            HttpResponseMessage lateResp = await client.PostAsync(
                $"/api/v1/payments/orders/{order.OrderId}/simulate-late", null);
            lateResp.StatusCode.Should().Be(HttpStatusCode.OK);
            PaymentWebhookResultDto? lateResult = await lateResp.Content.ReadFromJsonAsync<PaymentWebhookResultDto>(OrdersWebAppFactory.JsonOptions);
            lateResult!.Outcome.Should().Be(WebhookOutcome.RefundRequired);
            lateResult.OrderStatus.Should().Be(nameof(OrderStatus.RefundRequired));

            HttpResponseMessage refundResp = await client.PostAsJsonAsync(
                $"/api/v1/payments/orders/{order.OrderId}/refund",
                new RefundOrderRequest("Late simulation refund"));
            refundResp.StatusCode.Should().Be(HttpStatusCode.OK);

            await using AsyncServiceScope scope = _factory.Services.CreateAsyncScope();
            BookingDbContext bookingDb = scope.ServiceProvider.GetRequiredService<BookingDbContext>();
            Order dbOrder = await bookingDb.Orders.AsNoTracking().SingleAsync(o => o.Id == order.OrderId);
            dbOrder.Status.Should().Be(OrderStatus.Refunded);
            (await bookingDb.Tickets.CountAsync(t => t.OrderId == order.OrderId)).Should().Be(0);
        }
        finally
        {
            await _factory.ResetPaymentsDataAsync();
            await _factory.ResetFlagshipInventoryAsync();
        }
    }
}
