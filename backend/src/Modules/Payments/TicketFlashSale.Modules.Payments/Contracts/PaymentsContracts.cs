namespace TicketFlashSale.Modules.Payments.Contracts;

public enum PaymentStatus
{
    Pending = 0,
    Succeeded = 1,
    Failed = 2,
    Refunded = 3
}

public enum WebhookOutcome
{
    OrderConfirmed = 0,
    PaymentFailed = 1,
    RefundRequired = 2,
    Ignored = 3
}

public static class PaymentWebhookEventTypes
{
    public const string PaymentSucceeded = "payment.succeeded";
    public const string PaymentFailed = "payment.failed";
}

public sealed record PaymentSessionDto(
    Guid PaymentId,
    Guid OrderId,
    string Provider,
    decimal Amount,
    string Currency,
    PaymentStatus Status,
    DateTimeOffset ExpiresAt,
    DateTimeOffset ServerTime);

public sealed record PaymentWebhookResultDto(
    string ProviderEventId,
    Guid PaymentId,
    Guid OrderId,
    PaymentStatus PaymentStatus,
    string OrderStatus,
    WebhookOutcome Outcome,
    bool Duplicate);

public sealed record RefundDto(
    Guid RefundId,
    Guid PaymentId,
    Guid OrderId,
    decimal Amount,
    string Currency,
    string Status,
    string Reason,
    string ProviderRefundId,
    DateTimeOffset CreatedAt);

public sealed record PaymentTransactionSummaryDto(
    Guid PaymentId,
    string Provider,
    decimal Amount,
    string Currency,
    PaymentStatus Status);

public sealed record PaymentDetailsDto(
    Guid PaymentId,
    Guid OrderId,
    Guid UserId,
    string Provider,
    decimal Amount,
    string Currency,
    PaymentStatus Status);

public interface IWebhookSignatureVerifier
{
    bool VerifyWebhookSignature(ReadOnlySpan<byte> rawBody, string? signatureHeader);
}

public sealed record WebhookProcessingState(
    Guid WebhookEventId,
    Guid PaymentId,
    Guid OrderId,
    PaymentStatus PaymentStatus,
    bool Duplicate,
    WebhookOutcome? Outcome,
    bool RequiresOrderConfirmation);

// Webhook / simulate HTTP request payloads (deserialized by the API host).
public sealed record PaymentCheckoutRequest(Guid OrderId);

public sealed record PaymentWebhookRequest(
    string Provider,
    string ProviderEventId,
    string EventType,
    Guid PaymentId,
    Guid OrderId,
    decimal Amount,
    string Currency,
    string? FailureReason);

public enum SimulatedPaymentOutcome
{
    Succeeded = 0,
    Failed = 1
}

public sealed record SimulatePaymentRequest(
    SimulatedPaymentOutcome Outcome,
    string? FailureReason,
    string? ProviderEventId);

public sealed record RefundOrderRequest(string? Reason);
