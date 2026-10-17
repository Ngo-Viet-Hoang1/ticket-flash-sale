using TicketFlashSale.Modules.Booking.Contracts;
using TicketFlashSale.Shared.Primitives;

namespace TicketFlashSale.Modules.Booking.Data.Entities;

internal sealed class Order : Entity<Guid>
{
    public Guid UserId { get; private set; }
    public Guid EventId { get; private set; }
    public decimal TotalAmount { get; private set; }
    public string Currency { get; private set; } = "USD";
    public OrderStatus Status { get; private set; } = OrderStatus.Pending;
    public DateTimeOffset ExpiresAt { get; private set; }

    public ICollection<OrderItem> Items { get; private set; } = [];

    private Order()
    {
    }

    public Order(
        Guid userId,
        Guid eventId,
        decimal totalAmount,
        string currency,
        DateTimeOffset expiresAt)
    {
        if (userId == Guid.Empty)
        {
            throw new ArgumentException("User ID cannot be empty.", nameof(userId));
        }

        if (eventId == Guid.Empty)
        {
            throw new ArgumentException("Event ID cannot be empty.", nameof(eventId));
        }

        ArgumentOutOfRangeException.ThrowIfNegative(totalAmount);
        ArgumentException.ThrowIfNullOrWhiteSpace(currency);

        UserId = userId;
        EventId = eventId;
        TotalAmount = totalAmount;
        Currency = currency.ToUpperInvariant();
        Status = OrderStatus.Pending;
        ExpiresAt = expiresAt;
    }

    public void MarkPaid()
    {
        if (Status != OrderStatus.Pending)
        {
            throw new InvalidOperationException($"Cannot mark order paid in status '{Status}'.");
        }

        Status = OrderStatus.Paid;
    }

    public void Cancel()
    {
        if (Status != OrderStatus.Pending)
        {
            throw new InvalidOperationException($"Cannot cancel order in status '{Status}'.");
        }

        Status = OrderStatus.Cancelled;
    }

    public void MarkExpired()
    {
        if (Status != OrderStatus.Pending)
        {
            throw new InvalidOperationException($"Cannot mark order expired in status '{Status}'.");
        }

        Status = OrderStatus.Expired;
    }

    public void MarkRefundRequired()
    {
        if (Status is not (OrderStatus.Expired or OrderStatus.Cancelled))
        {
            throw new InvalidOperationException($"Cannot mark order refund required in status '{Status}'.");
        }

        Status = OrderStatus.RefundRequired;
    }

    public void MarkRefunded()
    {
        if (Status is not (OrderStatus.Paid or OrderStatus.RefundRequired))
        {
            throw new InvalidOperationException($"Cannot mark order refunded in status '{Status}'.");
        }

        Status = OrderStatus.Refunded;
    }
}
