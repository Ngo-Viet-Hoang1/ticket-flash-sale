using TicketFlashSale.Shared.Primitives;

namespace TicketFlashSale.Modules.Booking.Data.Entities;

internal sealed class OrderItem : Entity<Guid>
{
    public Guid OrderId { get; private set; }
    public Guid EventSeatId { get; private set; }
    public string SectionName { get; private set; } = string.Empty;
    public string SeatLabel { get; private set; } = string.Empty;
    public string TierName { get; private set; } = string.Empty;
    public decimal UnitPrice { get; private set; }

    public Order Order { get; private set; } = null!;
    public EventSeat EventSeat { get; private set; } = null!;

    private OrderItem()
    {
    }

    public OrderItem(
        Guid orderId,
        Guid eventSeatId,
        string sectionName,
        string seatLabel,
        string tierName,
        decimal unitPrice)
    {
        if (orderId == Guid.Empty)
        {
            throw new ArgumentException("Order ID cannot be empty.", nameof(orderId));
        }

        if (eventSeatId == Guid.Empty)
        {
            throw new ArgumentException("Event seat ID cannot be empty.", nameof(eventSeatId));
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(sectionName);
        ArgumentException.ThrowIfNullOrWhiteSpace(seatLabel);
        ArgumentException.ThrowIfNullOrWhiteSpace(tierName);
        ArgumentOutOfRangeException.ThrowIfNegative(unitPrice);

        OrderId = orderId;
        EventSeatId = eventSeatId;
        SectionName = sectionName;
        SeatLabel = seatLabel;
        TierName = tierName;
        UnitPrice = unitPrice;
    }
}
