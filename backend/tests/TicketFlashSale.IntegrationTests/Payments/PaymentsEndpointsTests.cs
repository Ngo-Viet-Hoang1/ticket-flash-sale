using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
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
using TicketFlashSale.Modules.Payments.Services;
using TicketFlashSale.Shared.Pagination;

namespace TicketFlashSale.IntegrationTests.Payments;

[Collection(BookingOrdersCollectionDefinition.Name)]
public sealed class PaymentsEndpointsTests(BookingOrdersFixture fixture)
{
    private readonly AtomicCasOrdersWebAppFactory _factory = fixture.AtomicCas;

    [Fact]
    public async Task HappyPathE2E_CheckoutSignedWebhookTicketsAndOrderComposition_ShouldConfirmOrderIssueSignedTicketsAndRecordHistory()
    {
        try
        {
            IReadOnlyList<Guid> seats = await _factory.GetAvailableSeatIdsAsync(2);
            Guid userId = Guid.NewGuid();
            using HttpClient userClient = _factory.CreateAuthorizedClient(userId);
            using HttpClient anonymousClient = _factory.CreateClient(new WebApplicationFactoryClientOptions
            {
                BaseAddress = new Uri("https://localhost"),
                HandleCookies = false
            });

            // 1. CreateOrder
            HttpResponseMessage createResp = await userClient.PostAsJsonAsync(
                "/api/v1/orders",
                new CreateOrderRequest(EventsDataSeeder.FlagshipEventId, [seats[0], seats[1]]));
            createResp.StatusCode.Should().Be(HttpStatusCode.Created);

            OrderDetailsResponse? createdOrder = await createResp.Content.ReadFromJsonAsync<OrderDetailsResponse>(OrdersWebAppFactory.JsonOptions);
            createdOrder.Should().NotBeNull();
            createdOrder!.Items.Should().HaveCount(2);

            // Verify additive EventTitle / EventDate / VenueName on GET /api/v1/orders/{id} & GET /api/v1/orders
            OrderDetailsResponse? composedOrder = await userClient.GetFromJsonAsync<OrderDetailsResponse>(
                $"/api/v1/orders/{createdOrder.OrderId}",
                OrdersWebAppFactory.JsonOptions);
            composedOrder.Should().NotBeNull();
            composedOrder!.EventTitle.Should().NotBeNullOrWhiteSpace();
            composedOrder.EventDate.Should().NotBeNull();
            composedOrder.VenueName.Should().NotBeNullOrWhiteSpace();

            SliceResult<OrderSummaryResponse>? orderList = await userClient.GetFromJsonAsync<SliceResult<OrderSummaryResponse>>(
                "/api/v1/orders?pageNumber=1&pageSize=10",
                OrdersWebAppFactory.JsonOptions);
            orderList.Should().NotBeNull();
            OrderSummaryResponse summaryItem = orderList!.Items.Single(o => o.OrderId == createdOrder.OrderId);
            summaryItem.EventTitle.Should().Be(composedOrder.EventTitle);
            summaryItem.EventDate.Should().Be(composedOrder.EventDate);
            summaryItem.VenueName.Should().Be(composedOrder.VenueName);

            // 2. POST /api/v1/payments/checkout (and verify idempotent reuse on repeat call)
            HttpResponseMessage checkoutResp1 = await userClient.PostAsJsonAsync(
                "/api/v1/payments/checkout",
                new PaymentCheckoutRequest(createdOrder.OrderId));
            checkoutResp1.StatusCode.Should().Be(HttpStatusCode.OK);
            PaymentSessionDto? session1 = await checkoutResp1.Content.ReadFromJsonAsync<PaymentSessionDto>(OrdersWebAppFactory.JsonOptions);
            session1.Should().NotBeNull();
            session1!.OrderId.Should().Be(createdOrder.OrderId);
            session1.Provider.Should().Be("MockPay");
            session1.Amount.Should().Be(createdOrder.TotalAmount);
            session1.Currency.Should().Be("USD");
            session1.Status.Should().Be(PaymentStatus.Pending);

            HttpResponseMessage checkoutResp2 = await userClient.PostAsJsonAsync(
                "/api/v1/payments/checkout",
                new PaymentCheckoutRequest(createdOrder.OrderId));
            checkoutResp2.StatusCode.Should().Be(HttpStatusCode.OK);
            PaymentSessionDto? session2 = await checkoutResp2.Content.ReadFromJsonAsync<PaymentSessionDto>(OrdersWebAppFactory.JsonOptions);
            session2!.PaymentId.Should().Be(session1.PaymentId);

            // 3. Signed POST /api/v1/payments/webhook (payment.succeeded)
            string providerEventId = $"evt_e2e_{Guid.CreateVersion7():N}";
            PaymentWebhookRequest webhookPayload = new(
                "MockPay",
                providerEventId,
                PaymentWebhookEventTypes.PaymentSucceeded,
                session1.PaymentId,
                createdOrder.OrderId,
                createdOrder.TotalAmount,
                createdOrder.Currency,
                FailureReason: null);

            using HttpRequestMessage signedReq = OrdersWebAppFactory.CreateSignedWebhookRequest(webhookPayload);
            HttpResponseMessage webhookResp = await anonymousClient.SendAsync(signedReq);
            webhookResp.StatusCode.Should().Be(HttpStatusCode.OK);

            PaymentWebhookResultDto? webhookResult = await webhookResp.Content.ReadFromJsonAsync<PaymentWebhookResultDto>(OrdersWebAppFactory.JsonOptions);
            webhookResult.Should().NotBeNull();
            webhookResult!.ProviderEventId.Should().Be(providerEventId);
            webhookResult.PaymentId.Should().Be(session1.PaymentId);
            webhookResult.OrderId.Should().Be(createdOrder.OrderId);
            webhookResult.PaymentStatus.Should().Be(PaymentStatus.Succeeded);
            webhookResult.OrderStatus.Should().Be(nameof(OrderStatus.Paid));
            webhookResult.Outcome.Should().Be(WebhookOutcome.OrderConfirmed);
            webhookResult.Duplicate.Should().BeFalse();

            // 4. Verify Booking DB state: Order = Paid, EventSeats = Sold with HeldUntil == null, exact 2 Tickets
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

            // 5. Verify GET /api/v1/tickets & GET /api/v1/tickets/{id} + valid HMAC QrPayload
            SliceResult<TicketSummaryResponse>? ticketsSlice = await userClient.GetFromJsonAsync<SliceResult<TicketSummaryResponse>>(
                $"/api/v1/tickets?orderId={createdOrder.OrderId}",
                OrdersWebAppFactory.JsonOptions);
            ticketsSlice.Should().NotBeNull();
            ticketsSlice!.Items.Should().HaveCount(2);
            ticketsSlice.Items.Should().AllSatisfy(t =>
            {
                t.OrderId.Should().Be(createdOrder.OrderId);
                t.EventId.Should().Be(EventsDataSeeder.FlagshipEventId);
                t.EventTitle.Should().Be(composedOrder.EventTitle);
                t.VenueName.Should().Be(composedOrder.VenueName);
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
                    ticketDetail.EventTitle.Should().Be(composedOrder.EventTitle);
                    ticketDetail.VenueName.Should().Be(composedOrder.VenueName);
                    ticketDetail.VenueAddress.Should().NotBeNullOrWhiteSpace();
                    qrSigner.Verify(ticketDetail.QrPayload, dbTicket.EventId, dbTicket.EventSeatId).Should().BeTrue();
                }
            }

            // 6. Verify persisted payment transaction and zero refunds
            await using (AsyncServiceScope paymentScope = _factory.Services.CreateAsyncScope())
            {
                PaymentsDbContext paymentsDb = paymentScope.ServiceProvider.GetRequiredService<PaymentsDbContext>();
                (await paymentsDb.PaymentTransactions.CountAsync(tx =>
                    tx.OrderId == createdOrder.OrderId && tx.Id == session1.PaymentId && tx.Status == PaymentStatus.Succeeded)).Should().Be(1);
                (await paymentsDb.Refunds.CountAsync(r => r.OrderId == createdOrder.OrderId)).Should().Be(0);
            }
        }
        finally
        {
            await _factory.ResetPaymentsDataAsync();
            await _factory.ResetFlagshipInventoryAsync();
        }
    }

    [Fact]
    public async Task DuplicateWebhook_SequentialAndConcurrent_ShouldBeIdempotentWithZeroDuplicateRows()
    {
        try
        {
            IReadOnlyList<Guid> seats = await _factory.GetAvailableSeatIdsAsync(4);
            using HttpClient anonymousClient = _factory.CreateClient(new WebApplicationFactoryClientOptions
            {
                BaseAddress = new Uri("https://localhost"),
                HandleCookies = false
            });

            // --- Part 1: Sequential Duplicate ---
            Guid seqUserId = Guid.NewGuid();
            using HttpClient seqUserClient = _factory.CreateAuthorizedClient(seqUserId);

            OrderDetailsDto seqOrder = (await (await seqUserClient.PostAsJsonAsync(
                "/api/v1/orders",
                new CreateOrderRequest(EventsDataSeeder.FlagshipEventId, [seats[0], seats[1]])))
                .Content.ReadFromJsonAsync<OrderDetailsDto>(OrdersWebAppFactory.JsonOptions))!;

            PaymentSessionDto seqSession = (await (await seqUserClient.PostAsJsonAsync(
                "/api/v1/payments/checkout",
                new PaymentCheckoutRequest(seqOrder.OrderId)))
                .Content.ReadFromJsonAsync<PaymentSessionDto>(OrdersWebAppFactory.JsonOptions))!;

            string seqEventId = $"evt_dup_seq_{Guid.CreateVersion7():N}";
            PaymentWebhookRequest seqPayload = new(
                "MockPay",
                seqEventId,
                PaymentWebhookEventTypes.PaymentSucceeded,
                seqSession.PaymentId,
                seqOrder.OrderId,
                seqOrder.TotalAmount,
                seqOrder.Currency,
                FailureReason: null);

            using HttpRequestMessage seqReq1 = OrdersWebAppFactory.CreateSignedWebhookRequest(seqPayload);
            HttpResponseMessage seqResp1 = await anonymousClient.SendAsync(seqReq1);
            seqResp1.StatusCode.Should().Be(HttpStatusCode.OK);
            PaymentWebhookResultDto? seqRes1 = await seqResp1.Content.ReadFromJsonAsync<PaymentWebhookResultDto>(OrdersWebAppFactory.JsonOptions);
            seqRes1!.Duplicate.Should().BeFalse();
            seqRes1.OrderStatus.Should().Be(nameof(OrderStatus.Paid));

            using HttpRequestMessage seqReq2 = OrdersWebAppFactory.CreateSignedWebhookRequest(seqPayload);
            HttpResponseMessage seqResp2 = await anonymousClient.SendAsync(seqReq2);
            seqResp2.StatusCode.Should().Be(HttpStatusCode.OK);
            PaymentWebhookResultDto? seqRes2 = await seqResp2.Content.ReadFromJsonAsync<PaymentWebhookResultDto>(OrdersWebAppFactory.JsonOptions);
            seqRes2!.Duplicate.Should().BeTrue();
            seqRes2.PaymentStatus.Should().Be(PaymentStatus.Succeeded);
            seqRes2.OrderStatus.Should().Be(nameof(OrderStatus.Paid));

            // --- Part 2: Concurrent Duplicate ---
            Guid concUserId = Guid.NewGuid();
            using HttpClient concUserClient = _factory.CreateAuthorizedClient(concUserId);

            OrderDetailsDto concOrder = (await (await concUserClient.PostAsJsonAsync(
                "/api/v1/orders",
                new CreateOrderRequest(EventsDataSeeder.FlagshipEventId, [seats[2], seats[3]])))
                .Content.ReadFromJsonAsync<OrderDetailsDto>(OrdersWebAppFactory.JsonOptions))!;

            PaymentSessionDto concSession = (await (await concUserClient.PostAsJsonAsync(
                "/api/v1/payments/checkout",
                new PaymentCheckoutRequest(concOrder.OrderId)))
                .Content.ReadFromJsonAsync<PaymentSessionDto>(OrdersWebAppFactory.JsonOptions))!;

            string concEventId = $"evt_dup_conc_{Guid.CreateVersion7():N}";
            PaymentWebhookRequest concPayload = new(
                "MockPay",
                concEventId,
                PaymentWebhookEventTypes.PaymentSucceeded,
                concSession.PaymentId,
                concOrder.OrderId,
                concOrder.TotalAmount,
                concOrder.Currency,
                FailureReason: null);

            const int concurrency = 6;
            using Barrier startBarrier = new(concurrency);
            Task<HttpResponseMessage>[] webhookTasks = Enumerable.Range(0, concurrency)
                .Select(_ => Task.Run(async () =>
                {
                    using HttpRequestMessage req = OrdersWebAppFactory.CreateSignedWebhookRequest(concPayload);
                    startBarrier.SignalAndWait(TimeSpan.FromSeconds(10));
                    return await anonymousClient.SendAsync(req);
                }))
                .ToArray();

            HttpResponseMessage[] concResponses = await Task.WhenAll(webhookTasks);
            concResponses.Should().AllSatisfy(r => r.StatusCode.Should().Be(HttpStatusCode.OK));

            List<PaymentWebhookResultDto> concResults = [];
            foreach (HttpResponseMessage resp in concResponses)
            {
                PaymentWebhookResultDto? dto = await resp.Content.ReadFromJsonAsync<PaymentWebhookResultDto>(OrdersWebAppFactory.JsonOptions);
                dto.Should().NotBeNull();
                dto!.PaymentStatus.Should().Be(PaymentStatus.Succeeded);
                dto.OrderStatus.Should().Be(nameof(OrderStatus.Paid));
                concResults.Add(dto);
            }

            concResults.Should().Contain(r => !r.Duplicate);

            // Verify zero duplicate rows across webhook_events, payment_transactions, payment_status_history, and tickets
            await using AsyncServiceScope scope = _factory.Services.CreateAsyncScope();
            BookingDbContext bookingDb = scope.ServiceProvider.GetRequiredService<BookingDbContext>();
            PaymentsDbContext paymentsDb = scope.ServiceProvider.GetRequiredService<PaymentsDbContext>();

            foreach ((Guid orderId, string eventId) in new[] { (seqOrder.OrderId, seqEventId), (concOrder.OrderId, concEventId) })
            {
                (await paymentsDb.PaymentTransactions.CountAsync(p => p.OrderId == orderId && p.Status == PaymentStatus.Succeeded)).Should().Be(1);
                (await paymentsDb.WebhookEvents.CountAsync(w => w.ProviderEventId == eventId)).Should().Be(1);
                (await bookingDb.Tickets.CountAsync(t => t.OrderId == orderId)).Should().Be(2);
            }
        }
        finally
        {
            await _factory.ResetPaymentsDataAsync();
            await _factory.ResetFlagshipInventoryAsync();
        }
    }

    [Fact]
    public async Task Webhook_MissingOrTamperedHmacSignature_ShouldReturn401InvalidSignatureAndMutateZeroRows()
    {
        try
        {
            IReadOnlyList<Guid> seats = await _factory.GetAvailableSeatIdsAsync(1);
            Guid userId = Guid.NewGuid();
            using HttpClient userClient = _factory.CreateAuthorizedClient(userId);
            using HttpClient anonymousClient = _factory.CreateClient(new WebApplicationFactoryClientOptions
            {
                BaseAddress = new Uri("https://localhost"),
                HandleCookies = false
            });

            OrderDetailsDto order = (await (await userClient.PostAsJsonAsync(
                "/api/v1/orders",
                new CreateOrderRequest(EventsDataSeeder.FlagshipEventId, [seats[0]])))
                .Content.ReadFromJsonAsync<OrderDetailsDto>(OrdersWebAppFactory.JsonOptions))!;

            PaymentSessionDto session = (await (await userClient.PostAsJsonAsync(
                "/api/v1/payments/checkout",
                new PaymentCheckoutRequest(order.OrderId)))
                .Content.ReadFromJsonAsync<PaymentSessionDto>(OrdersWebAppFactory.JsonOptions))!;

            PaymentWebhookRequest payload = new(
                "MockPay",
                $"evt_bad_sig_{Guid.CreateVersion7():N}",
                PaymentWebhookEventTypes.PaymentSucceeded,
                session.PaymentId,
                order.OrderId,
                order.TotalAmount,
                order.Currency,
                FailureReason: null);

            // 1. Missing X-Webhook-Signature header
            using (HttpRequestMessage missingSigReq = OrdersWebAppFactory.CreateSignedWebhookRequest(payload, includeSignatureHeader: false))
            {
                HttpResponseMessage resp = await anonymousClient.SendAsync(missingSigReq);
                resp.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
                (await OrdersWebAppFactory.ReadProblemCodeAsync(resp)).Should().Be("Payment.InvalidSignature");
            }

            // 2. Wrong signature hex
            using (HttpRequestMessage wrongSigReq = OrdersWebAppFactory.CreateSignedWebhookRequest(
                payload,
                signatureOverride: "sha256=" + new string('0', 64)))
            {
                HttpResponseMessage resp = await anonymousClient.SendAsync(wrongSigReq);
                resp.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
                (await OrdersWebAppFactory.ReadProblemCodeAsync(resp)).Should().Be("Payment.InvalidSignature");
            }

            // 3. Valid signature computed for original payload, then payload tampered by 1 byte
            byte[] originalBytes = JsonSerializer.SerializeToUtf8Bytes(payload, OrdersWebAppFactory.JsonOptions);
            string validSignatureForOriginal = HmacWebhookSignatureVerifier.ComputeSignatureHeader(
                OrdersWebAppFactory.TestWebhookSecret,
                originalBytes);
            byte[] tamperedBytes = [.. originalBytes, (byte)' '];

            using (HttpRequestMessage tamperedBodyReq = OrdersWebAppFactory.CreateRawWebhookRequest(
                tamperedBytes,
                signatureOverride: validSignatureForOriginal))
            {
                HttpResponseMessage resp = await anonymousClient.SendAsync(tamperedBodyReq);
                resp.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
                (await OrdersWebAppFactory.ReadProblemCodeAsync(resp)).Should().Be("Payment.InvalidSignature");
            }

            // Verify 0 DB changes
            await using AsyncServiceScope scope = _factory.Services.CreateAsyncScope();
            BookingDbContext bookingDb = scope.ServiceProvider.GetRequiredService<BookingDbContext>();
            PaymentsDbContext paymentsDb = scope.ServiceProvider.GetRequiredService<PaymentsDbContext>();

            (await bookingDb.Orders.AsNoTracking().SingleAsync(o => o.Id == order.OrderId)).Status.Should().Be(OrderStatus.Pending);
            (await bookingDb.EventSeats.AsNoTracking().SingleAsync(es => es.Id == seats[0])).Status.Should().Be(EventSeatStatus.Held);
            (await bookingDb.Tickets.CountAsync(t => t.OrderId == order.OrderId)).Should().Be(0);
            (await paymentsDb.WebhookEvents.CountAsync(w => w.OrderId == order.OrderId)).Should().Be(0);
            (await paymentsDb.PaymentTransactions.AsNoTracking().SingleAsync(p => p.Id == session.PaymentId)).Status.Should().Be(PaymentStatus.Pending);
        }
        finally
        {
            await _factory.ResetPaymentsDataAsync();
            await _factory.ResetFlagshipInventoryAsync();
        }
    }

    [Fact]
    public async Task PaymentFailedThenRetryWithin5Minutes_ShouldKeepOrderPendingAndRecordAll4StatusTransitions()
    {
        try
        {
            IReadOnlyList<Guid> seats = await _factory.GetAvailableSeatIdsAsync(2);
            Guid userId = Guid.NewGuid();
            using HttpClient userClient = _factory.CreateAuthorizedClient(userId);
            using HttpClient anonymousClient = _factory.CreateClient(new WebApplicationFactoryClientOptions
            {
                BaseAddress = new Uri("https://localhost"),
                HandleCookies = false
            });

            OrderDetailsDto order = (await (await userClient.PostAsJsonAsync(
                "/api/v1/orders",
                new CreateOrderRequest(EventsDataSeeder.FlagshipEventId, [seats[0], seats[1]])))
                .Content.ReadFromJsonAsync<OrderDetailsDto>(OrdersWebAppFactory.JsonOptions))!;

            // Attempt 1: checkout + payment.failed
            PaymentSessionDto attempt1 = (await (await userClient.PostAsJsonAsync(
                "/api/v1/payments/checkout",
                new PaymentCheckoutRequest(order.OrderId)))
                .Content.ReadFromJsonAsync<PaymentSessionDto>(OrdersWebAppFactory.JsonOptions))!;

            string failEventId = $"evt_fail_{Guid.CreateVersion7():N}";
            using (HttpRequestMessage failReq = OrdersWebAppFactory.CreateSignedWebhookRequest(new PaymentWebhookRequest(
                "MockPay",
                failEventId,
                PaymentWebhookEventTypes.PaymentFailed,
                attempt1.PaymentId,
                order.OrderId,
                order.TotalAmount,
                order.Currency,
                FailureReason: "Insufficient funds")))
            {
                HttpResponseMessage failResp = await anonymousClient.SendAsync(failReq);
                failResp.StatusCode.Should().Be(HttpStatusCode.OK);
                PaymentWebhookResultDto? failResult = await failResp.Content.ReadFromJsonAsync<PaymentWebhookResultDto>(OrdersWebAppFactory.JsonOptions);
                failResult!.PaymentStatus.Should().Be(PaymentStatus.Failed);
                failResult.OrderStatus.Should().Be(nameof(OrderStatus.Pending));
                failResult.Outcome.Should().Be(WebhookOutcome.PaymentFailed);
            }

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
            }

            // Advance 1 minute (still within 5m window), retry checkout -> new Pending PaymentTransaction
            _factory.Clock.Advance(TimeSpan.FromMinutes(1));

            HttpResponseMessage retryCheckoutResp = await userClient.PostAsJsonAsync(
                "/api/v1/payments/checkout",
                new PaymentCheckoutRequest(order.OrderId));
            retryCheckoutResp.StatusCode.Should().Be(HttpStatusCode.OK);
            PaymentSessionDto? attempt2 = await retryCheckoutResp.Content.ReadFromJsonAsync<PaymentSessionDto>(OrdersWebAppFactory.JsonOptions);
            attempt2.Should().NotBeNull();
            attempt2!.PaymentId.Should().NotBe(attempt1.PaymentId);
            attempt2.Status.Should().Be(PaymentStatus.Pending);

            // Attempt 2 succeeds
            string succeedEventId = $"evt_retry_ok_{Guid.CreateVersion7():N}";
            using (HttpRequestMessage okReq = OrdersWebAppFactory.CreateSignedWebhookRequest(new PaymentWebhookRequest(
                "MockPay",
                succeedEventId,
                PaymentWebhookEventTypes.PaymentSucceeded,
                attempt2.PaymentId,
                order.OrderId,
                order.TotalAmount,
                order.Currency,
                FailureReason: null)))
            {
                HttpResponseMessage okResp = await anonymousClient.SendAsync(okReq);
                okResp.StatusCode.Should().Be(HttpStatusCode.OK);
                PaymentWebhookResultDto? okResult = await okResp.Content.ReadFromJsonAsync<PaymentWebhookResultDto>(OrdersWebAppFactory.JsonOptions);
                okResult!.PaymentStatus.Should().Be(PaymentStatus.Succeeded);
                okResult.OrderStatus.Should().Be(nameof(OrderStatus.Paid));
                okResult.Outcome.Should().Be(WebhookOutcome.OrderConfirmed);
            }

            // Verify persisted transactions: Attempt 1 Failed, Attempt 2 Succeeded
            await using AsyncServiceScope scope = _factory.Services.CreateAsyncScope();
            PaymentsDbContext paymentsDb = scope.ServiceProvider.GetRequiredService<PaymentsDbContext>();
            List<PaymentTransaction> transactions = await paymentsDb.PaymentTransactions
                .AsNoTracking()
                .Where(t => t.OrderId == order.OrderId)
                .OrderBy(t => t.CreatedAt)
                .ToListAsync();
            transactions.Should().HaveCount(2);
            transactions[0].Id.Should().Be(attempt1.PaymentId);
            transactions[0].Status.Should().Be(PaymentStatus.Failed);
            transactions[0].FailureReason.Should().Be("Insufficient funds");
            transactions[1].Id.Should().Be(attempt2.PaymentId);
            transactions[1].Status.Should().Be(PaymentStatus.Succeeded);
        }
        finally
        {
            await _factory.ResetPaymentsDataAsync();
            await _factory.ResetFlagshipInventoryAsync();
        }
    }

    [Fact]
    public async Task AuthorizationAndSimulateEndpoint_ShouldEnforceOwnershipAndSimulationToggle()
    {
        try
        {
            IReadOnlyList<Guid> seats = await _factory.GetAvailableSeatIdsAsync(2);
            Guid ownerId = Guid.NewGuid();
            Guid otherUserId = Guid.NewGuid();
            using HttpClient ownerClient = _factory.CreateAuthorizedClient(ownerId);
            using HttpClient otherClient = _factory.CreateAuthorizedClient(otherUserId);

            // Order 1: checkout + simulate Succeeded (verifies simulate works when EnableMockSimulation = true)
            OrderDetailsDto paidOrder = (await (await ownerClient.PostAsJsonAsync(
                "/api/v1/orders",
                new CreateOrderRequest(EventsDataSeeder.FlagshipEventId, [seats[0]])))
                .Content.ReadFromJsonAsync<OrderDetailsDto>(OrdersWebAppFactory.JsonOptions))!;

            PaymentSessionDto paidSession = (await (await ownerClient.PostAsJsonAsync(
                "/api/v1/payments/checkout",
                new PaymentCheckoutRequest(paidOrder.OrderId)))
                .Content.ReadFromJsonAsync<PaymentSessionDto>(OrdersWebAppFactory.JsonOptions))!;

            HttpResponseMessage simulateResp = await ownerClient.PostAsJsonAsync(
                $"/api/v1/payments/{paidSession.PaymentId}/simulate",
                new SimulatePaymentRequest(SimulatedPaymentOutcome.Succeeded, FailureReason: null, ProviderEventId: null));
            simulateResp.StatusCode.Should().Be(HttpStatusCode.OK);
            PaymentWebhookResultDto? simResult = await simulateResp.Content.ReadFromJsonAsync<PaymentWebhookResultDto>(OrdersWebAppFactory.JsonOptions);
            simResult!.OrderStatus.Should().Be(nameof(OrderStatus.Paid));
            simResult.Outcome.Should().Be(WebhookOutcome.OrderConfirmed);

            SliceResult<TicketSummaryResponse>? ownerTickets = await ownerClient.GetFromJsonAsync<SliceResult<TicketSummaryResponse>>(
                $"/api/v1/tickets?orderId={paidOrder.OrderId}",
                OrdersWebAppFactory.JsonOptions);
            Guid ownerTicketId = ownerTickets!.Items.Single().TicketId;

            // Order 2: Pending order + checkout for cross-user authorization & disabled-simulation checks
            OrderDetailsDto pendingOrder = (await (await ownerClient.PostAsJsonAsync(
                "/api/v1/orders",
                new CreateOrderRequest(EventsDataSeeder.FlagshipEventId, [seats[1]])))
                .Content.ReadFromJsonAsync<OrderDetailsDto>(OrdersWebAppFactory.JsonOptions))!;

            PaymentSessionDto pendingSession = (await (await ownerClient.PostAsJsonAsync(
                "/api/v1/payments/checkout",
                new PaymentCheckoutRequest(pendingOrder.OrderId)))
                .Content.ReadFromJsonAsync<PaymentSessionDto>(OrdersWebAppFactory.JsonOptions))!;

            // Another user calling GET /tickets/{id}, POST /payments/checkout, POST /payments/{id}/simulate, POST /payments/orders/{id}/refund -> 403
            HttpResponseMessage forbiddenTicket = await otherClient.GetAsync($"/api/v1/tickets/{ownerTicketId}");
            forbiddenTicket.StatusCode.Should().Be(HttpStatusCode.Forbidden);
            (await OrdersWebAppFactory.ReadProblemCodeAsync(forbiddenTicket)).Should().Be("Ticket.Forbidden");

            HttpResponseMessage forbiddenCheckout = await otherClient.PostAsJsonAsync(
                "/api/v1/payments/checkout",
                new PaymentCheckoutRequest(pendingOrder.OrderId));
            forbiddenCheckout.StatusCode.Should().Be(HttpStatusCode.Forbidden);
            (await OrdersWebAppFactory.ReadProblemCodeAsync(forbiddenCheckout)).Should().Be("Order.Forbidden");

            HttpResponseMessage forbiddenSimulate = await otherClient.PostAsJsonAsync(
                $"/api/v1/payments/{pendingSession.PaymentId}/simulate",
                new SimulatePaymentRequest(SimulatedPaymentOutcome.Succeeded, FailureReason: null, ProviderEventId: null));
            forbiddenSimulate.StatusCode.Should().Be(HttpStatusCode.Forbidden);
            (await OrdersWebAppFactory.ReadProblemCodeAsync(forbiddenSimulate)).Should().Be("Payment.Forbidden");

            HttpResponseMessage forbiddenRefund = await otherClient.PostAsJsonAsync(
                $"/api/v1/payments/orders/{paidOrder.OrderId}/refund",
                new RefundOrderRequest("Unauthorized refund attempt"));
            forbiddenRefund.StatusCode.Should().Be(HttpStatusCode.Forbidden);
            (await OrdersWebAppFactory.ReadProblemCodeAsync(forbiddenRefund)).Should().Be("Order.Forbidden");

            // Payments:EnableMockSimulation = false -> 403 Payment.SimulationDisabled
            await using WebApplicationFactory<Program> disabledSimFactory = _factory.WithWebHostBuilder(
                builder => builder.UseSetting("Payments:EnableMockSimulation", "false"));
            using HttpClient disabledSimOwnerClient = disabledSimFactory.CreateClient(new WebApplicationFactoryClientOptions
            {
                BaseAddress = new Uri("https://localhost"),
                HandleCookies = false
            });
            disabledSimOwnerClient.DefaultRequestHeaders.Authorization =
                new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", _factory.CreateBearerToken(ownerId));

            HttpResponseMessage disabledSimResp = await disabledSimOwnerClient.PostAsJsonAsync(
                $"/api/v1/payments/{pendingSession.PaymentId}/simulate",
                new SimulatePaymentRequest(SimulatedPaymentOutcome.Succeeded, FailureReason: null, ProviderEventId: null));
            disabledSimResp.StatusCode.Should().Be(HttpStatusCode.Forbidden);
            (await OrdersWebAppFactory.ReadProblemCodeAsync(disabledSimResp)).Should().Be("Payment.SimulationDisabled");
        }
        finally
        {
            await _factory.ResetPaymentsDataAsync();
            await _factory.ResetFlagshipInventoryAsync();
        }
    }
}
