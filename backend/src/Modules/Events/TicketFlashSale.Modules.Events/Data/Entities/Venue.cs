using TicketFlashSale.Shared.Primitives;

namespace TicketFlashSale.Modules.Events.Data.Entities;

internal sealed class Venue : Entity<Guid>
{
    public string Name { get; set; } = string.Empty;
    public string Address { get; set; } = string.Empty;
    public string City { get; set; } = string.Empty;
    public int TotalCapacity { get; set; }

    public ICollection<Section> Sections { get; set; } = [];
    public ICollection<Event> Events { get; set; } = [];

    public Venue()
    {
    }

    public Venue(string name, string address, string city, int totalCapacity)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentException.ThrowIfNullOrWhiteSpace(address);
        ArgumentException.ThrowIfNullOrWhiteSpace(city);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(totalCapacity);

        Name = name;
        Address = address;
        City = city;
        TotalCapacity = totalCapacity;
    }

    public Venue(Guid id, string name, string address, string city, int totalCapacity)
        : this(name, address, city, totalCapacity)
    {
        Id = id;
    }
}
