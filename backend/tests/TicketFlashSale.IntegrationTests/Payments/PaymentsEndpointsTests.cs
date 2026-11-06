using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using TicketFlashSale.API.Contracts;
using TicketFlashSale.IntegrationTests.Booking;
using TicketFlashSale.Modules.Booking.Contracts;
using TicketFlashSale.Modules.Booking.Data;
using TicketFlashSale.Modules.Booking.Data.Entities;
using TicketFlashSale.Modules.Booking.Services;
using TicketFlashSale.Modules.Events.Data;
using TicketFlashSale.Modules.Payments.Contracts;
using TicketFlashSale.Modules.Payments.Data;
using TicketFlashSale.Modules.Payments.Data.Entities;
using TicketFlashSale.Shared.Pagination;

namespace TicketFlashSale.IntegrationTests.Payments;

[Collection(BookingOrdersCollectionDefinition.Name)]
public sealed class PaymentsEndpointsTests(BookingOrdersFixture fixture)
{
    private readonly AtomicCasOrdersWebAppFactory _factory = fixture.AtomicCas;

    [Fact]
    public async Task HappyPathE2E_CreateOrderPayTicketsAndOrderComposition_ShouldConfirmOrderIssueSignedTicketsAndRecordPayment()
    {
        try
        {
            IReadOnlyList<Guid> seats = await _factory.GetAvailableSeatIdsAsync(2);
            Guid userId = Guid.NewGuid();
            using HttpClient userClient = _factory.CreateAuthorizedClient(userId);

            // 1. CreateOrder
            HttpResponseMessage createResp = await userClient.PostAsJsonAsync(
                "/api/v1/orders",
                new CreateOrderRequest(EventsDataSeeder.FlagshipEventId, [seats[0], seats[1]]));
            createResp.StatusCode.Should().Be(HttpStatusCode.Created);

            OrderDetailsResponse? createdOrder = await createResp.Content.ReadFromJsonAsync<OrderDetailsResponse>(OrdersWebAppFactory.JsonOptions);
            createdOrder.Should().NotBeNull();
            createdOrder!.Items.Should().HaveCount(2);

            // Verify nested EventBriefDto on GET /api/v1/orders/{id} & GET /api/v1/orders
            OrderDetailsResponse? composedOrder = await userClient.GetFromJsonAsync<OrderDetailsResponse>(
                $"/api/v1/orders/{createdOrder.OrderId}",
                OrdersWebAppFactory.JsonOptions);
            composedOrder.Should().NotBeNull();
            composedOrder!.Event.Should().NotBeNull();
            composedOrder.Event!.Title.Should().NotBeNullOrWhiteSpace();
            composedOrder.Event.EventDate.Should().NotBe(default);
            composedOrder.Event.VenueName.Should().NotBeNullOrWhiteSpace();

            SliceResult<OrderSummaryResponse>? orderList = await userClient.GetFromJsonAsync<SliceResult<OrderSummaryResponse>>(
                "/api/v1/orders?pageNumber=1&pageSize=10",
                OrdersWebAppFactory.JsonOptions);
            orderList.Should().NotBeNull();
            OrderSummaryResponse summaryItem = orderList!.Items.Single(o => o.OrderId == createdOrder.OrderId);
            summaryItem.Event.Should().Be(composedOrder.Event);

            // 2. POST /api/v1/payments/mock/orders/{orderId}/pay
            HttpResponseMessage payResp = await userClient.PostAsJsonAsync(
                $"/api/v1/payments/mock/orders/{createdOrder.OrderId}/pay",
                new PayOrderRequest(PaymentStatus.Succeeded));
            payResp.StatusCode.Should().Be(HttpStatusCode.OK);

            PayOrderResponse? payResult = await payResp.Content.ReadFromJsonAsync<PayOrderResponse>(OrdersWebAppFactory.JsonOptions);
            payResult.Should().NotBeNull();
            payResult!.PaymentId.Should().NotBeEmpty();
            payResult.PaymentStatus.Should().Be(PaymentStatus.Succeeded);
            payResult.OrderStatus.Should().Be(OrderStatus.Paid);
            payResult.FailureReason.Should().BeNull();

            // 3. Verify Booking DB state: Order = Paid, EventSeats = Sold with HeldUntil == null, exact 2 Tickets
            List<Ticket> dbTickets;
            await using (AsyncServiceScope scope = _factory.Services.CreateAsyncScope())
            {
                BookingDbContext bookingDb = scope.ServiceProvider.GetRequiredService<BookingDbContext>();

                Order dbOrder = await bookingDb.Orders.AsNoTracking().SingleAsync(o => o.Id == createdOrder.OrderId);
                dbOrder.Status.Should().Be(OrderStatus.Paid);

                List<EventSeat> dbSeats = await bookingDb.EventSeats
                    .AsNoTracking()
                    .Where(es => es.Id == seats[0] || es.Id == seats[1])
                    .ToListAsync();
                dbSeats.Should().HaveCount(2);
                dbSeats.Should().AllSatisfy(s =>
                {
                    s.Status.Should().Be(EventSeatStatus.Sold);
                    s.HeldUntil.Should().BeNull();
                    s.OwnerUserId.Should().Be(userId);
                    s.CurrentOrderId.Should().Be(createdOrder.OrderId);
                });

                dbTickets = await bookingDb.Tickets
                    .AsNoTracking()
                    .Where(t => t.OrderId == createdOrder.OrderId)
                    .ToListAsync();
                dbTickets.Should().HaveCount(2);
                dbTickets.Should().AllSatisfy(t =>
                {
                    t.Status.Should().Be(TicketStatus.Issued);
                    t.UserId.Should().Be(userId);
                    t.TicketCode.Should().StartWith("TFS-");
                });
            }

            // 4. Verify GET /api/v1/tickets & GET /api/v1/tickets/{id} + valid HMAC QrPayload
            SliceResult<TicketSummaryResponse>? ticketsSlice = await userClient.GetFromJsonAsync<SliceResult<TicketSummaryResponse>>(
                $"/api/v1/tickets?orderId={createdOrder.OrderId}",
                OrdersWebAppFactory.JsonOptions);
            ticketsSlice.Should().NotBeNull();
            ticketsSlice!.Items.Should().HaveCount(2);
            ticketsSlice.Items.Should().AllSatisfy(t =>
            {
                t.EventId.Should().Be(EventsDataSeeder.FlagshipEventId);
                t.Event.Should().NotBeNull();
                t.Event!.Title.Should().Be(composedOrder.Event.Title);
                t.Event.VenueName.Should().Be(composedOrder.Event.VenueName);
                t.RowLabel.Should().NotBeNullOrWhiteSpace();
                t.SeatNumber.Should().BeGreaterThan(0);
                t.Status.Should().Be(TicketStatus.Issued);
            });

            await using (AsyncServiceScope signerScope = _factory.Services.CreateAsyncScope())
            {
                TicketQrSigner qrSigner = signerScope.ServiceProvider.GetRequiredService<TicketQrSigner>();
                foreach (Ticket dbTicket in dbTickets)
                {
                    TicketDetailsResponse? ticketDetail = await userClient.GetFromJsonAsync<TicketDetailsResponse>(
                        $"/api/v1/tickets/{dbTicket.Id}",
                        OrdersWebAppFactory.JsonOptions);
                    ticketDetail.Should().NotBeNull();
                    ticketDetail!.TicketId.Should().Be(dbTicket.Id);
                    ticketDetail.Event.Should().Be(composedOrder.Event);
                    ticketDetail.Event!.VenueAddress.Should().NotBeNullOrWhiteSpace();
                    qrSigner.Verify(ticketDetail.QrPayload, dbTicket.EventId, dbTicket.EventSeatId).Should().BeTrue();
                }
            }

            // 5. Verify persisted payment transaction
            await using (AsyncServiceScope paymentScope = _factory.Services.CreateAsyncScope())
            {
                PaymentsDbContext paymentsDb = paymentScope.ServiceProvider.GetRequiredService<PaymentsDbContext>();
                (await paymentsDb.PaymentTransactions.CountAsync(tx =>
                    tx.OrderId == createdOrder.OrderId
                    && tx.Id == payResult.PaymentId
                    && tx.Status == PaymentStatus.Succeeded)).Should().Be(1);
            }
        }
        finally
        {
            await _factory.ResetPaymentsDataAsync();
            await _factory.ResetFlagshipInventoryAsync();
        }
    }

    [Fact]
    public async Task DuplicatePay_ConcurrentAndSequential_ShouldEnforceSingleSucceededPaymentAndZeroDuplicateTickets()
    {
        try
        {
            IReadOnlyList<Guid> seats = await _factory.GetAvailableSeatIdsAsync(4);

            // --- Part 1: Sequential Duplicate ---
            Guid seqUserId = Guid.NewGuid();
            using HttpClient seqUserClient = _factory.CreateAuthorizedClient(seqUserId);

            OrderDetailsDto seqOrder = (await (await seqUserClient.PostAsJsonAsync(
                "/api/v1/orders",
                new CreateOrderRequest(EventsDataSeeder.FlagshipEventId, [seats[0], seats[1]])))
                .Content.ReadFromJsonAsync<OrderDetailsDto>(OrdersWebAppFactory.JsonOptions))!;

            HttpResponseMessage seqResp1 = await seqUserClient.PostAsJsonAsync(
                $"/api/v1/payments/mock/orders/{seqOrder.OrderId}/pay",
                new PayOrderRequest(PaymentStatus.Succeeded));
            seqResp1.StatusCode.Should().Be(HttpStatusCode.OK);
            PayOrderResponse? seqRes1 = await seqResp1.Content.ReadFromJsonAsync<PayOrderResponse>(OrdersWebAppFactory.JsonOptions);
            seqRes1!.PaymentStatus.Should().Be(PaymentStatus.Succeeded);
            seqRes1.OrderStatus.Should().Be(OrderStatus.Paid);

            HttpResponseMessage seqResp2 = await seqUserClient.PostAsJsonAsync(
                $"/api/v1/payments/mock/orders/{seqOrder.OrderId}/pay",
                new PayOrderRequest(PaymentStatus.Succeeded));
            seqResp2.StatusCode.Should().Be(HttpStatusCode.Conflict);
            (await OrdersWebAppFactory.ReadProblemCodeAsync(seqResp2)).Should().Be("Order.NotPayable");

            // --- Part 2: Concurrent Duplicate ---
            Guid concUserId = Guid.NewGuid();
            using HttpClient concUserClient = _factory.CreateAuthorizedClient(concUserId);

            OrderDetailsDto concOrder = (await (await concUserClient.PostAsJsonAsync(
                "/api/v1/orders",
                new CreateOrderRequest(EventsDataSeeder.FlagshipEventId, [seats[2], seats[3]])))
                .Content.ReadFromJsonAsync<OrderDetailsDto>(OrdersWebAppFactory.JsonOptions))!;

            const int concurrency = 6;
            using Barrier startBarrier = new(concurrency);
            Task<HttpResponseMessage>[] payTasks = Enumerable.Range(0, concurrency)
                .Select(_ => Task.Run(async () =>
                {
                    using HttpClient client = _factory.CreateAuthorizedClient(concUserId);
                    startBarrier.SignalAndWait(TimeSpan.FromSeconds(10));
                    return await client.PostAsJsonAsync(
                        $"/api/v1/payments/mock/orders/{concOrder.OrderId}/pay",
                        new PayOrderRequest(PaymentStatus.Succeeded));
                }))
                .ToArray();

            HttpResponseMessage[] concResponses = await Task.WhenAll(payTasks);

            List<PayOrderResponse> okResults = [];
            foreach (HttpResponseMessage resp in concResponses)
            {
                if (resp.StatusCode == HttpStatusCode.OK)
                {
                    PayOrderResponse? dto = await resp.Content.ReadFromJsonAsync<PayOrderResponse>(OrdersWebAppFactory.JsonOptions);
                    dto.Should().NotBeNull();
                    dto!.PaymentStatus.Should().Be(PaymentStatus.Succeeded);
                    dto.OrderStatus.Should().Be(OrderStatus.Paid);
                    okResults.Add(dto);
                }
                else
                {
                    resp.StatusCode.Should().Be(HttpStatusCode.Conflict);
                    (await OrdersWebAppFactory.ReadProblemCodeAsync(resp)).Should().Be("Order.NotPayable");
                }
            }

            okResults.Should().NotBeEmpty();
            okResults.Select(r => r.PaymentId).Distinct().Should().ContainSingle();

            await using AsyncServiceScope scope = _factory.Services.CreateAsyncScope();
            BookingDbContext bookingDb = scope.ServiceProvider.GetRequiredService<BookingDbContext>();
            PaymentsDbContext paymentsDb = scope.ServiceProvider.GetRequiredService<PaymentsDbContext>();

            foreach (Guid orderId in new[] { seqOrder.OrderId, concOrder.OrderId })
            {
                (await paymentsDb.PaymentTransactions.CountAsync(p => p.OrderId == orderId && p.Status == PaymentStatus.Succeeded)).Should().Be(1);
                (await bookingDb.Tickets.CountAsync(t => t.OrderId == orderId)).Should().Be(2);
                (await bookingDb.Orders.AsNoTracking().SingleAsync(o => o.Id == orderId)).Status.Should().Be(OrderStatus.Paid);
            }
        }
        finally
        {
            await _factory.ResetPaymentsDataAsync();
            await _factory.ResetFlagshipInventoryAsync();
        }
    }

    [Fact]
    public async Task PaymentFailedThenRetryWithin5Minutes_ShouldKeepOrderPendingThenConfirmOnRetry()
    {
        try
        {
            IReadOnlyList<Guid> seats = await _factory.GetAvailableSeatIdsAsync(2);
            Guid userId = Guid.NewGuid();
            using HttpClient userClient = _factory.CreateAuthorizedClient(userId);

            OrderDetailsDto order = (await (await userClient.PostAsJsonAsync(
                "/api/v1/orders",
                new CreateOrderRequest(EventsDataSeeder.FlagshipEventId, [seats[0], seats[1]])))
                .Content.ReadFromJsonAsync<OrderDetailsDto>(OrdersWebAppFactory.JsonOptions))!;

            // Attempt 1: Failed
            HttpResponseMessage failResp = await userClient.PostAsJsonAsync(
                $"/api/v1/payments/mock/orders/{order.OrderId}/pay",
                new PayOrderRequest(PaymentStatus.Failed, "Insufficient funds"));
            failResp.StatusCode.Should().Be(HttpStatusCode.OK);
            PayOrderResponse? failResult = await failResp.Content.ReadFromJsonAsync<PayOrderResponse>(OrdersWebAppFactory.JsonOptions);
            failResult.Should().NotBeNull();
            failResult!.PaymentStatus.Should().Be(PaymentStatus.Failed);
            failResult.OrderStatus.Should().Be(OrderStatus.Pending);
            failResult.FailureReason.Should().Be("Insufficient funds");

            // Order stays Pending and seats stay Held
            await using (AsyncServiceScope midScope = _factory.Services.CreateAsyncScope())
            {
                BookingDbContext bookingDb = midScope.ServiceProvider.GetRequiredService<BookingDbContext>();
                (await bookingDb.Orders.AsNoTracking().SingleAsync(o => o.Id == order.OrderId)).Status.Should().Be(OrderStatus.Pending);
                List<EventSeat> midSeats = await bookingDb.EventSeats
                    .AsNoTracking()
                    .Where(es => es.Id == seats[0] || es.Id == seats[1])
                    .ToListAsync();
                midSeats.Should().AllSatisfy(s => s.Status.Should().Be(EventSeatStatus.Held));
                (await bookingDb.Tickets.CountAsync(t => t.OrderId == order.OrderId)).Should().Be(0);
            }

            // Advance 1 minute (still within 5m window), retry -> Succeeded
            _factory.Clock.Advance(TimeSpan.FromMinutes(1));

            HttpResponseMessage okResp = await userClient.PostAsJsonAsync(
                $"/api/v1/payments/mock/orders/{order.OrderId}/pay",
                new PayOrderRequest(PaymentStatus.Succeeded));
            okResp.StatusCode.Should().Be(HttpStatusCode.OK);
            PayOrderResponse? okResult = await okResp.Content.ReadFromJsonAsync<PayOrderResponse>(OrdersWebAppFactory.JsonOptions);
            okResult.Should().NotBeNull();
            okResult!.PaymentId.Should().NotBe(failResult.PaymentId);
            okResult.PaymentStatus.Should().Be(PaymentStatus.Succeeded);
            okResult.OrderStatus.Should().Be(OrderStatus.Paid);

            // Verify persisted transactions & tickets
            await using AsyncServiceScope scope = _factory.Services.CreateAsyncScope();
            BookingDbContext finalBookingDb = scope.ServiceProvider.GetRequiredService<BookingDbContext>();
            PaymentsDbContext paymentsDb = scope.ServiceProvider.GetRequiredService<PaymentsDbContext>();

            (await finalBookingDb.Tickets.CountAsync(t => t.OrderId == order.OrderId)).Should().Be(2);

            List<PaymentTransaction> transactions = await paymentsDb.PaymentTransactions
                .AsNoTracking()
                .Where(t => t.OrderId == order.OrderId)
                .OrderBy(t => t.CreatedAt)
                .ToListAsync();
            transactions.Should().HaveCount(2);
            transactions[0].Id.Should().Be(failResult.PaymentId);
            transactions[0].Status.Should().Be(PaymentStatus.Failed);
            transactions[0].FailureReason.Should().Be("Insufficient funds");
            transactions[1].Id.Should().Be(okResult.PaymentId);
            transactions[1].Status.Should().Be(PaymentStatus.Succeeded);
        }
        finally
        {
            await _factory.ResetPaymentsDataAsync();
            await _factory.ResetFlagshipInventoryAsync();
        }
    }

    [Fact]
    public async Task AuthorizationSimulationToggleAndNonDevGuard_ShouldEnforceSecurityBoundaries()
    {
        try
        {
            IReadOnlyList<Guid> seats = await _factory.GetAvailableSeatIdsAsync(2);
            Guid ownerId = Guid.NewGuid();
            Guid otherUserId = Guid.NewGuid();
            using HttpClient ownerClient = _factory.CreateAuthorizedClient(ownerId);
            using HttpClient otherClient = _factory.CreateAuthorizedClient(otherUserId);

            // Order 1: Paid order -> verify cross-user ticket GET returns 403 Ticket.Forbidden
            OrderDetailsDto paidOrder = (await (await ownerClient.PostAsJsonAsync(
                "/api/v1/orders",
                new CreateOrderRequest(EventsDataSeeder.FlagshipEventId, [seats[0]])))
                .Content.ReadFromJsonAsync<OrderDetailsDto>(OrdersWebAppFactory.JsonOptions))!;

            HttpResponseMessage payResp = await ownerClient.PostAsJsonAsync(
                $"/api/v1/payments/mock/orders/{paidOrder.OrderId}/pay",
                new PayOrderRequest(PaymentStatus.Succeeded));
            payResp.StatusCode.Should().Be(HttpStatusCode.OK);

            SliceResult<TicketSummaryResponse>? ownerTickets = await ownerClient.GetFromJsonAsync<SliceResult<TicketSummaryResponse>>(
                $"/api/v1/tickets?orderId={paidOrder.OrderId}",
                OrdersWebAppFactory.JsonOptions);
            Guid ownerTicketId = ownerTickets!.Items.Single().TicketId;

            HttpResponseMessage forbiddenTicket = await otherClient.GetAsync($"/api/v1/tickets/{ownerTicketId}");
            forbiddenTicket.StatusCode.Should().Be(HttpStatusCode.Forbidden);
            (await OrdersWebAppFactory.ReadProblemCodeAsync(forbiddenTicket)).Should().Be("Ticket.Forbidden");

            // Order 2: Pending order -> cross-user pay returns 403 Order.Forbidden
            OrderDetailsDto pendingOrder = (await (await ownerClient.PostAsJsonAsync(
                "/api/v1/orders",
                new CreateOrderRequest(EventsDataSeeder.FlagshipEventId, [seats[1]])))
                .Content.ReadFromJsonAsync<OrderDetailsDto>(OrdersWebAppFactory.JsonOptions))!;

            HttpResponseMessage forbiddenPay = await otherClient.PostAsJsonAsync(
                $"/api/v1/payments/mock/orders/{pendingOrder.OrderId}/pay",
                new PayOrderRequest(PaymentStatus.Succeeded));
            forbiddenPay.StatusCode.Should().Be(HttpStatusCode.Forbidden);
            (await OrdersWebAppFactory.ReadProblemCodeAsync(forbiddenPay)).Should().Be("Order.Forbidden");

            // Payments:EnableMockSimulation = false -> 403 Payment.SimulationDisabled
            await using WebApplicationFactory<Program> disabledSimFactory = _factory.WithWebHostBuilder(
                builder => builder.UseSetting("Payments:EnableMockSimulation", "false"));
            using HttpClient disabledSimOwnerClient = disabledSimFactory.CreateClient(new WebApplicationFactoryClientOptions
            {
                BaseAddress = new Uri("https://localhost"),
                HandleCookies = false
            });
            disabledSimOwnerClient.DefaultRequestHeaders.Authorization =
                new AuthenticationHeaderValue("Bearer", _factory.CreateBearerToken(ownerId));

            HttpResponseMessage disabledSimResp = await disabledSimOwnerClient.PostAsJsonAsync(
                $"/api/v1/payments/mock/orders/{pendingOrder.OrderId}/pay",
                new PayOrderRequest(PaymentStatus.Succeeded));
            disabledSimResp.StatusCode.Should().Be(HttpStatusCode.Forbidden);
            (await OrdersWebAppFactory.ReadProblemCodeAsync(disabledSimResp)).Should().Be("Payment.SimulationDisabled");

            // Production + Payments:EnableMockSimulation = true -> fail fast on startup
            await using WebApplicationFactory<Program> prodSimFactory = _factory.WithWebHostBuilder(builder =>
            {
                builder.UseEnvironment(Environments.Production);
                builder.UseSetting("Payments:EnableMockSimulation", "true");
            });

            Action startProdWithSimulation = () => _ = prodSimFactory.Services;
            startProdWithSimulation.Should().Throw<InvalidOperationException>()
                .WithMessage("*EnableMockSimulation*");
        }
        finally
        {
            await _factory.ResetPaymentsDataAsync();
            await _factory.ResetFlagshipInventoryAsync();
        }
    }
}
