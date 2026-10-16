using TicketFlashSale.Shared.Primitives;

namespace TicketFlashSale.Modules.Events.Data.Entities;

internal sealed class Section : Entity<Guid>
{
    public Guid VenueId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public int DisplayOrder { get; set; }
    public int Capacity { get; set; }

    public Venue Venue { get; set; } = null!;
    public ICollection<Seat> Seats { get; set; } = [];
    public ICollection<EventSeat> EventSeats { get; set; } = [];

    public Section()
    {
    }

    public Section(Guid venueId, string name, int displayOrder, int capacity, string? description = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(capacity);

        VenueId = venueId;
        Name = name;
        DisplayOrder = displayOrder;
        Capacity = capacity;
        Description = description;
    }
}
