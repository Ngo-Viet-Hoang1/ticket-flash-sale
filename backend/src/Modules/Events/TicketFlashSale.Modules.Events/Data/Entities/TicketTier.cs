using TicketFlashSale.Shared.Primitives;

namespace TicketFlashSale.Modules.Events.Data.Entities;

internal sealed class TicketTier : Entity<Guid>
{
    public Guid EventId { get; private set; }
    public string Name { get; private set; } = string.Empty;
    public string? ColorCode { get; private set; }
    public decimal Price { get; private set; }
    public string Currency { get; private set; } = "USD";

    public Event Event { get; set; } = null!;
    public ICollection<EventSeat> EventSeats { get; set; } = [];

    public TicketTier()
    {
    }

    public TicketTier(Guid eventId, string name, decimal price, string currency = "USD", string? colorCode = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentException.ThrowIfNullOrWhiteSpace(currency);
        ArgumentOutOfRangeException.ThrowIfNegative(price);

        EventId = eventId;
        Name = name;
        Price = price;
        Currency = currency.ToUpperInvariant();
        ColorCode = colorCode;
    }
}
