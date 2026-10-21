using TicketFlashSale.Modules.Booking.Contracts;
using TicketFlashSale.Shared.Primitives;

namespace TicketFlashSale.Modules.Booking.Data.Entities;

internal sealed class EventSeat : Entity<Guid>
{
    public Guid EventId { get; private set; }
    public Guid SectionId { get; private set; }
    public Guid SeatId { get; private set; }
    public Guid TicketTierId { get; private set; }
    public string SectionName { get; private set; } = string.Empty;
    public string RowLabel { get; private set; } = string.Empty;
    public int SeatNumber { get; private set; }
    public string TierName { get; private set; } = string.Empty;
    public decimal UnitPrice { get; private set; }
    public EventSeatStatus Status { get; private set; } = EventSeatStatus.Available;
    public Guid? OwnerUserId { get; private set; }
    public DateTimeOffset? HeldUntil { get; private set; }
    public Guid? CurrentOrderId { get; private set; }

    private EventSeat()
    {
    }

    public EventSeat(
        Guid eventId,
        Guid sectionId,
        Guid seatId,
        Guid ticketTierId,
        string sectionName,
        string rowLabel,
        int seatNumber,
        string tierName,
        decimal unitPrice)
    {
        if (eventId == Guid.Empty)
        {
            throw new ArgumentException("Event ID cannot be empty.", nameof(eventId));
        }

        if (sectionId == Guid.Empty)
        {
            throw new ArgumentException("Section ID cannot be empty.", nameof(sectionId));
        }

        if (seatId == Guid.Empty)
        {
            throw new ArgumentException("Seat ID cannot be empty.", nameof(seatId));
        }

        if (ticketTierId == Guid.Empty)
        {
            throw new ArgumentException("Ticket tier ID cannot be empty.", nameof(ticketTierId));
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(sectionName);
        ArgumentException.ThrowIfNullOrWhiteSpace(rowLabel);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(seatNumber);
        ArgumentException.ThrowIfNullOrWhiteSpace(tierName);
        ArgumentOutOfRangeException.ThrowIfNegative(unitPrice);

        EventId = eventId;
        SectionId = sectionId;
        SeatId = seatId;
        TicketTierId = ticketTierId;
        SectionName = sectionName;
        RowLabel = rowLabel;
        SeatNumber = seatNumber;
        TierName = tierName;
        UnitPrice = unitPrice;
        Status = EventSeatStatus.Available;
    }

    internal void Hold(Guid userId, DateTimeOffset heldUntil, Guid orderId)
    {
        if (userId == Guid.Empty)
        {
            throw new ArgumentException("User ID cannot be empty.", nameof(userId));
        }

        if (orderId == Guid.Empty)
        {
            throw new ArgumentException("Order ID cannot be empty.", nameof(orderId));
        }

        Status = EventSeatStatus.Held;
        OwnerUserId = userId;
        HeldUntil = heldUntil;
        CurrentOrderId = orderId;
    }
}
