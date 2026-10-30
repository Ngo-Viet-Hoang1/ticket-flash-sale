using TicketFlashSale.Modules.Payments.Contracts;
using TicketFlashSale.Shared.Primitives;

namespace TicketFlashSale.Modules.Payments.Data.Entities;

internal sealed class PaymentTransaction : Entity<Guid>
{
    public Guid OrderId { get; private set; }
    public Guid UserId { get; private set; }
    public string Provider { get; private set; } = string.Empty;
    public decimal Amount { get; private set; }
    public string Currency { get; private set; } = "USD";
    public PaymentStatus Status { get; private set; } = PaymentStatus.Pending;
    public string? ProviderTransactionId { get; private set; }
    public string? FailureReason { get; private set; }

    private PaymentTransaction()
    {
    }

    public PaymentTransaction(
        Guid orderId,
        Guid userId,
        string provider,
        decimal amount,
        string currency,
        string? providerTransactionId)
    {
        if (orderId == Guid.Empty)
        {
            throw new ArgumentException("Order ID cannot be empty.", nameof(orderId));
        }

        if (userId == Guid.Empty)
        {
            throw new ArgumentException("User ID cannot be empty.", nameof(userId));
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(provider);
        ArgumentException.ThrowIfNullOrWhiteSpace(currency);
        ArgumentOutOfRangeException.ThrowIfNegative(amount);

        OrderId = orderId;
        UserId = userId;
        Provider = provider;
        Amount = amount;
        Currency = currency.ToUpperInvariant();
        ProviderTransactionId = providerTransactionId;
        Status = PaymentStatus.Pending;
    }

    public static bool CanTransition(PaymentStatus from, PaymentStatus to) => (from, to) switch
    {
        (PaymentStatus.Pending, PaymentStatus.Succeeded) => true,
        (PaymentStatus.Pending, PaymentStatus.Failed) => true,
        (PaymentStatus.Failed, PaymentStatus.Succeeded) => true,
        (PaymentStatus.Succeeded, PaymentStatus.Refunded) => true,
        _ => false
    };
}
