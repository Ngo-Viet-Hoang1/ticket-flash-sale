using TicketFlashSale.Shared.Primitives;

namespace TicketFlashSale.Modules.Payments.Data.Entities;

internal sealed class Refund : Entity<Guid>
{
    public const string SucceededStatus = "Succeeded";

    public Guid PaymentTransactionId { get; private set; }
    public Guid OrderId { get; private set; }
    public decimal Amount { get; private set; }
    public string Currency { get; private set; } = "USD";
    public string Reason { get; private set; } = string.Empty;
    public string Status { get; private set; } = SucceededStatus;
    public string ProviderRefundId { get; private set; } = string.Empty;

    private Refund()
    {
    }

    public Refund(
        Guid paymentTransactionId,
        Guid orderId,
        decimal amount,
        string currency,
        string reason,
        string providerRefundId)
    {
        if (paymentTransactionId == Guid.Empty)
        {
            throw new ArgumentException("Payment transaction ID cannot be empty.", nameof(paymentTransactionId));
        }

        if (orderId == Guid.Empty)
        {
            throw new ArgumentException("Order ID cannot be empty.", nameof(orderId));
        }

        ArgumentOutOfRangeException.ThrowIfNegative(amount);
        ArgumentException.ThrowIfNullOrWhiteSpace(currency);
        ArgumentException.ThrowIfNullOrWhiteSpace(reason);
        ArgumentException.ThrowIfNullOrWhiteSpace(providerRefundId);

        PaymentTransactionId = paymentTransactionId;
        OrderId = orderId;
        Amount = amount;
        Currency = currency.ToUpperInvariant();
        Reason = reason;
        ProviderRefundId = providerRefundId;
        Status = SucceededStatus;
    }
}
