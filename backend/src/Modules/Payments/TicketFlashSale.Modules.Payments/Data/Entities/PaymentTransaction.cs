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
    public PaymentStatus Status { get; private set; }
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
        PaymentStatus status,
        string? providerTransactionId,
        string? failureReason)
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

        if (!Enum.IsDefined(status))
        {
            throw new ArgumentOutOfRangeException(nameof(status), status, "Invalid payment status.");
        }

        OrderId = orderId;
        UserId = userId;
        Provider = provider;
        Amount = amount;
        Currency = currency.ToUpperInvariant();
        Status = status;
        ProviderTransactionId = providerTransactionId;
        FailureReason = failureReason;
    }
}
