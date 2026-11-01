using System.Text.Json;
using System.Text.Json.Serialization;
using MediatR;
using Microsoft.Extensions.Options;
using TicketFlashSale.Modules.Booking.Contracts;
using TicketFlashSale.Modules.Booking.Features.ConfirmOrder;
using TicketFlashSale.Modules.Booking.Features.GetOrderById;
using TicketFlashSale.Modules.Booking.Features.GetOrderPaymentInfo;
using TicketFlashSale.Modules.Booking.Features.MarkOrderRefunded;
using TicketFlashSale.Modules.Payments.Contracts;
using TicketFlashSale.Modules.Payments.Features.BeginWebhookProcessing;
using TicketFlashSale.Modules.Payments.Features.CompleteWebhookProcessing;
using TicketFlashSale.Modules.Payments.Features.CreatePendingPayment;
using TicketFlashSale.Modules.Payments.Features.GetPaymentById;
using TicketFlashSale.Modules.Payments.Features.GetRefundByOrderId;
using TicketFlashSale.Modules.Payments.Features.RecordRefund;
using TicketFlashSale.Modules.Payments.Options;
using TicketFlashSale.Shared.Exceptions;

namespace TicketFlashSale.API.Services;

public sealed class PaymentOrchestrator(
    ISender sender,
    IOptions<PaymentsOptions> paymentOptions,
    IWebhookSignatureVerifier signatureVerifier)
{
    private static readonly JsonSerializerOptions WebhookJsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    public async Task<PaymentSessionDto> StartCheckoutAsync(
        Guid orderId,
        Guid currentUserId,
        CancellationToken ct)
    {
        RequireNonEmpty(orderId, "orderId", "Order ID is required.");

        OrderDetailsDto order = await sender.Send(new GetOrderByIdQuery(orderId, currentUserId), ct);

        if (order.Status == OrderStatus.Expired)
        {
            throw new ConflictException("Order.Expired", "Order has expired and can no longer be paid.");
        }

        if (order.Status != OrderStatus.Pending)
        {
            throw new ConflictException(
                "Order.NotPayable",
                $"Order in status '{order.Status}' is not payable.");
        }

        PaymentTransactionSummaryDto payment = await sender.Send(
            new CreateOrGetPendingPaymentCommand(order.OrderId, currentUserId, order.TotalAmount, order.Currency),
            ct);

        return new PaymentSessionDto(
            payment.PaymentId,
            order.OrderId,
            payment.Provider,
            payment.Amount,
            payment.Currency,
            payment.Status,
            order.ExpiresAt,
            order.ServerTime);
    }

    public async Task<PaymentWebhookResultDto> SimulatePaymentAsync(
        Guid paymentId,
        Guid currentUserId,
        bool isAdmin,
        SimulatePaymentRequest request,
        CancellationToken ct)
    {
        RequireNonEmpty(paymentId, "paymentId", "Payment ID is required.");

        if (!Enum.IsDefined(request.Outcome))
        {
            throw new ValidationException(new Dictionary<string, string[]>
            {
                ["outcome"] = ["Outcome must be 'Succeeded' or 'Failed'."]
            });
        }

        EnsureMockSimulationEnabled();

        PaymentDetailsDto payment = await sender.Send(new GetPaymentByIdQuery(paymentId), ct);
        if (payment.UserId != currentUserId && !isAdmin)
        {
            throw new ForbiddenException(
                "Payment.Forbidden",
                "You do not have permission to simulate this payment.");
        }

        if (payment.Status is PaymentStatus.Succeeded or PaymentStatus.Refunded)
        {
            throw new ConflictException(
                "Payment.AlreadyFinalized",
                $"Payment '{paymentId}' is already in status '{payment.Status}'.");
        }

        OrderPaymentInfoDto order = await sender.Send(new GetOrderPaymentInfoQuery(payment.OrderId), ct);
        if (order.Status is OrderStatus.Paid or OrderStatus.Cancelled or OrderStatus.RefundRequired or OrderStatus.Refunded)
        {
            throw new ConflictException(
                "Order.NotPayable",
                $"Order in status '{order.Status}' is not payable.");
        }

        string providerEventId = string.IsNullOrWhiteSpace(request.ProviderEventId)
            ? $"sim_{Guid.CreateVersion7():N}"
            : request.ProviderEventId.Trim();

        string eventType = request.Outcome == SimulatedPaymentOutcome.Succeeded
            ? PaymentWebhookEventTypes.PaymentSucceeded
            : PaymentWebhookEventTypes.PaymentFailed;

        PaymentWebhookRequest payload = new(
            payment.Provider,
            providerEventId,
            eventType,
            payment.PaymentId,
            payment.OrderId,
            payment.Amount,
            payment.Currency,
            request.FailureReason);

        return await ProcessWebhookCoreAsync(payload, ct);
    }

    public async Task<PaymentWebhookResultDto> SimulateLatePaymentAsync(
        Guid orderId,
        Guid currentUserId,
        bool isAdmin,
        CancellationToken ct)
    {
        RequireNonEmpty(orderId, "orderId", "Order ID is required.");
        EnsureMockSimulationEnabled();

        OrderPaymentInfoDto order = await sender.Send(new GetOrderPaymentInfoQuery(orderId), ct);
        if (order.UserId != currentUserId && !isAdmin)
        {
            throw new ForbiddenException(
                "Order.Forbidden",
                "You do not have permission to simulate payment for this order.");
        }

        if (order.Status is not (OrderStatus.Expired or OrderStatus.Cancelled))
        {
            throw new ConflictException(
                "Order.NotPayable",
                $"Late payment can only be simulated for expired or cancelled orders (current status: '{order.Status}').");
        }

        PaymentTransactionSummaryDto payment = await sender.Send(
            new CreateOrGetPendingPaymentCommand(order.OrderId, order.UserId, order.TotalAmount, order.Currency),
            ct);

        PaymentWebhookRequest payload = new(
            payment.Provider,
            $"sim_late_{Guid.CreateVersion7():N}",
            PaymentWebhookEventTypes.PaymentSucceeded,
            payment.PaymentId,
            order.OrderId,
            payment.Amount,
            payment.Currency,
            FailureReason: null);

        return await ProcessWebhookCoreAsync(payload, ct);
    }

    public async Task<PaymentWebhookResultDto> ProcessSignedWebhookAsync(
        byte[] rawBody,
        string? signatureHeader,
        CancellationToken ct)
    {
        if (!signatureVerifier.VerifyWebhookSignature(rawBody, signatureHeader))
        {
            throw new UnauthorizedException(
                "Payment.InvalidSignature",
                "Missing or invalid webhook signature.");
        }

        PaymentWebhookRequest payload;
        try
        {
            payload = JsonSerializer.Deserialize<PaymentWebhookRequest>(rawBody, WebhookJsonOptions)
                ?? throw InvalidWebhookBody();
        }
        catch (JsonException)
        {
            throw InvalidWebhookBody();
        }

        return await ProcessWebhookCoreAsync(payload, ct);
    }

    public async Task<RefundDto> RefundOrderAsync(
        Guid orderId,
        Guid currentUserId,
        bool isAdmin,
        string? reason,
        CancellationToken ct)
    {
        RequireNonEmpty(orderId, "orderId", "Order ID is required.");

        OrderPaymentInfoDto order = await sender.Send(new GetOrderPaymentInfoQuery(orderId), ct);
        if (order.UserId != currentUserId && !isAdmin)
        {
            throw new ForbiddenException(
                "Order.Forbidden",
                "You do not have permission to refund this order.");
        }

        RefundDto? existingRefund = await sender.Send(new GetRefundByOrderIdQuery(orderId), ct);
        if (existingRefund is not null)
        {
            if (order.Status == OrderStatus.RefundRequired)
            {
                await sender.Send(new MarkOrderRefundedCommand(orderId), ct);
            }

            return existingRefund;
        }

        if (order.Status != OrderStatus.RefundRequired)
        {
            throw new ConflictException(
                "Order.NotRefundable",
                $"Order in status '{order.Status}' is not eligible for refund.");
        }

        RefundDto refund = await sender.Send(new RecordRefundCommand(orderId, reason), ct);
        await sender.Send(new MarkOrderRefundedCommand(orderId), ct);
        return refund;
    }

    private void EnsureMockSimulationEnabled()
    {
        PaymentsOptions options = paymentOptions.Value;
        if (!options.EnableMockSimulation || options.Provider != PaymentsOptions.MockPayProvider)
        {
            throw new ForbiddenException(
                "Payment.SimulationDisabled",
                "Payment simulation is disabled for the current payment provider configuration.");
        }
    }

    private static ValidationException InvalidWebhookBody() =>
        new(new Dictionary<string, string[]>
        {
            ["body"] = ["Invalid JSON webhook payload."]
        });

    private static void RequireNonEmpty(Guid id, string field, string message)
    {
        if (id == Guid.Empty)
        {
            throw new ValidationException(new Dictionary<string, string[]>
            {
                [field] = [message]
            });
        }
    }

    private async Task<PaymentWebhookResultDto> ProcessWebhookCoreAsync(
        PaymentWebhookRequest payload,
        CancellationToken ct)
    {
        WebhookProcessingState state = await sender.Send(new BeginWebhookProcessingCommand(payload), ct);

        if (state.Duplicate)
        {
            OrderPaymentInfoDto orderContext = await sender.Send(new GetOrderPaymentInfoQuery(state.OrderId), ct);
            return new PaymentWebhookResultDto(
                payload.ProviderEventId,
                state.PaymentId,
                state.OrderId,
                state.PaymentStatus,
                orderContext.Status.ToString(),
                state.Outcome ?? WebhookOutcome.Ignored,
                Duplicate: true);
        }

        if (state.RequiresOrderConfirmation)
        {
            ConfirmOrderResult confirm = await sender.Send(
                new ConfirmOrderCommand(state.OrderId, state.PaymentId), ct);

            WebhookOutcome finalOutcome = confirm.Outcome == ConfirmOrderOutcome.RefundRequired
                ? WebhookOutcome.RefundRequired
                : WebhookOutcome.OrderConfirmed;

            await sender.Send(new CompleteWebhookProcessingCommand(state.WebhookEventId, finalOutcome), ct);

            return new PaymentWebhookResultDto(
                payload.ProviderEventId,
                state.PaymentId,
                state.OrderId,
                state.PaymentStatus,
                confirm.OrderStatus.ToString(),
                finalOutcome,
                Duplicate: false);
        }

        OrderPaymentInfoDto currentOrder = await sender.Send(new GetOrderPaymentInfoQuery(state.OrderId), ct);
        return new PaymentWebhookResultDto(
            payload.ProviderEventId,
            state.PaymentId,
            state.OrderId,
            state.PaymentStatus,
            currentOrder.Status.ToString(),
            state.Outcome ?? WebhookOutcome.Ignored,
            Duplicate: false);
    }
}
