using TicketFlashSale.Modules.Events.Contracts;
using TicketFlashSale.Shared.Primitives;

namespace TicketFlashSale.Modules.Events.Data.Entities;

internal sealed class EventSeat : Entity<Guid>, IVersionedEntity
{
    public Guid EventId { get; private set; }
    public Guid SectionId { get; private set; }
    public Guid SeatId { get; private set; }
    public Guid TicketTierId { get; private set; }
    public EventSeatStatus Status { get; private set; } = EventSeatStatus.Available;
    public Guid? HeldBy { get; private set; }
    public DateTimeOffset? HoldUntil { get; private set; }
    public uint Version { get; private set; }

    public Event Event { get; set; } = null!;
    public Section Section { get; set; } = null!;
    public Seat Seat { get; set; } = null!;
    public TicketTier TicketTier { get; set; } = null!;

    public EventSeat()
    {
    }

    public EventSeat(Guid eventId, Guid sectionId, Guid seatId, Guid ticketTierId)
    {
        EventId = eventId;
        SectionId = sectionId;
        SeatId = seatId;
        TicketTierId = ticketTierId;
        Status = EventSeatStatus.Available;
        Version = 0;
    }

    public bool IsAvailable() => Status == EventSeatStatus.Available;

    public bool IsHoldExpired(DateTimeOffset utcNow) =>
        Status == EventSeatStatus.Held && HoldUntil.HasValue && HoldUntil.Value <= utcNow;

    public void Hold(Guid userId, DateTimeOffset holdUntil)
    {
        Status = EventSeatStatus.Held;
        HeldBy = userId;
        HoldUntil = holdUntil;
        Version++;
    }

    public void Release()
    {
        Status = EventSeatStatus.Available;
        HeldBy = null;
        HoldUntil = null;
        Version++;
    }

    public void Confirm()
    {
        Status = EventSeatStatus.Sold;
        HoldUntil = null;
        Version++;
    }
}
