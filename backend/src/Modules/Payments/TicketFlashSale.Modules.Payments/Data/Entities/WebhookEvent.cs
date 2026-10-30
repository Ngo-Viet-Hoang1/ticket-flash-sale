using TicketFlashSale.Modules.Payments.Contracts;
using TicketFlashSale.Shared.Primitives;

namespace TicketFlashSale.Modules.Payments.Data.Entities;

internal enum WebhookProcessingStatus
{
    Processing = 0,
    Processed = 1
}

internal sealed class WebhookEvent : Entity<Guid>
{
    public string Provider { get; private set; } = string.Empty;
    public string ProviderEventId { get; private set; } = string.Empty;
    public string EventType { get; private set; } = string.Empty;
    public Guid? PaymentTransactionId { get; private set; }
    public Guid OrderId { get; private set; }
    public WebhookProcessingStatus ProcessingStatus { get; private set; } = WebhookProcessingStatus.Processing;
    public WebhookOutcome? Outcome { get; private set; }
    public DateTimeOffset? ProcessedAt { get; private set; }

    private WebhookEvent()
    {
    }

    public WebhookEvent(
        string provider,
        string providerEventId,
        string eventType,
        Guid? paymentTransactionId,
        Guid orderId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(provider);
        ArgumentException.ThrowIfNullOrWhiteSpace(providerEventId);
        ArgumentException.ThrowIfNullOrWhiteSpace(eventType);

        if (orderId == Guid.Empty)
        {
            throw new ArgumentException("Order ID cannot be empty.", nameof(orderId));
        }

        Provider = provider;
        ProviderEventId = providerEventId;
        EventType = eventType;
        PaymentTransactionId = paymentTransactionId;
        OrderId = orderId;
        ProcessingStatus = WebhookProcessingStatus.Processing;
    }
}
