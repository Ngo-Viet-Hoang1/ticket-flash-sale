using TicketFlashSale.Modules.Booking.Contracts;
using TicketFlashSale.Shared.Primitives;

namespace TicketFlashSale.Modules.Booking.Data.Entities;

internal sealed class Ticket : Entity<Guid>
{
    public Guid OrderId { get; private set; }
    public Guid EventId { get; private set; }
    public Guid EventSeatId { get; private set; }
    public Guid UserId { get; private set; }
    public string TicketCode { get; private set; } = string.Empty;
    public string QrPayload { get; private set; } = string.Empty;
    public TicketStatus Status { get; private set; } = TicketStatus.Issued;
    public DateTimeOffset? CheckedInAt { get; private set; }

    public Order Order { get; private set; } = null!;
    public EventSeat EventSeat { get; private set; } = null!;

    private Ticket()
    {
    }

    public Ticket(
        Guid id,
        Guid orderId,
        Guid eventId,
        Guid eventSeatId,
        Guid userId,
        string ticketCode,
        string qrPayload)
        : this(orderId, eventId, eventSeatId, userId, ticketCode, qrPayload)
    {
        if (id == Guid.Empty)
        {
            throw new ArgumentException("Ticket ID cannot be empty.", nameof(id));
        }

        Id = id;
    }

    public Ticket(
        Guid orderId,
        Guid eventId,
        Guid eventSeatId,
        Guid userId,
        string ticketCode,
        string qrPayload)
    {
        if (orderId == Guid.Empty)
        {
            throw new ArgumentException("Order ID cannot be empty.", nameof(orderId));
        }

        if (eventId == Guid.Empty)
        {
            throw new ArgumentException("Event ID cannot be empty.", nameof(eventId));
        }

        if (eventSeatId == Guid.Empty)
        {
            throw new ArgumentException("Event seat ID cannot be empty.", nameof(eventSeatId));
        }

        if (userId == Guid.Empty)
        {
            throw new ArgumentException("User ID cannot be empty.", nameof(userId));
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(ticketCode);
        ArgumentException.ThrowIfNullOrWhiteSpace(qrPayload);

        OrderId = orderId;
        EventId = eventId;
        EventSeatId = eventSeatId;
        UserId = userId;
        TicketCode = ticketCode;
        QrPayload = qrPayload;
        Status = TicketStatus.Issued;
    }

    public void MarkUsed(DateTimeOffset checkedInAt)
    {
        if (Status != TicketStatus.Issued)
        {
            throw new InvalidOperationException($"Cannot check in ticket in status '{Status}'.");
        }

        Status = TicketStatus.Used;
        CheckedInAt = checkedInAt;
    }

    public void Void()
    {
        if (Status == TicketStatus.Voided)
        {
            throw new InvalidOperationException("Ticket is already voided.");
        }

        Status = TicketStatus.Voided;
    }
}
