using TicketFlashSale.Modules.Events.Contracts;
using TicketFlashSale.Shared.Primitives;

namespace TicketFlashSale.Modules.Events.Data.Entities;

internal sealed class EventSeat : Entity<Guid>, IVersionedEntity
{
    public Guid EventId { get; set; }
    public Guid SectionId { get; set; }
    public Guid SeatId { get; set; }
    public Guid TicketTierId { get; set; }
    public EventSeatStatus Status { get; set; } = EventSeatStatus.Available;
    public Guid? HeldBy { get; set; }
    public DateTimeOffset? HoldUntil { get; set; }
    public uint Version { get; set; }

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
        SetUpdatedAt(DateTimeOffset.UtcNow);
    }

    public void Release()
    {
        Status = EventSeatStatus.Available;
        HeldBy = null;
        HoldUntil = null;
        Version++;
        SetUpdatedAt(DateTimeOffset.UtcNow);
    }

    public void Confirm()
    {
        Status = EventSeatStatus.Sold;
        HoldUntil = null;
        Version++;
        SetUpdatedAt(DateTimeOffset.UtcNow);
    }
}
