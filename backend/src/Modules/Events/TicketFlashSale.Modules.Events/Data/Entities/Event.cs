using TicketFlashSale.Modules.Events.Contracts;
using TicketFlashSale.Shared.Primitives;

namespace TicketFlashSale.Modules.Events.Data.Entities;

internal sealed class Event : Entity<Guid>
{
    public string Title { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string? BannerUrl { get; set; }
    public Guid VenueId { get; set; }
    public Guid OrganizerId { get; set; }
    public EventStatus Status { get; set; } = EventStatus.Draft;
    public EventCategory Category { get; set; } = EventCategory.Concert;
    public DateTimeOffset EventDate { get; set; }
    public DateTimeOffset SaleStartAt { get; set; }
    public DateTimeOffset SaleEndAt { get; set; }

    public Venue Venue { get; set; } = null!;
    public ICollection<TicketTier> TicketTiers { get; set; } = [];
    public ICollection<EventSeat> EventSeats { get; set; } = [];

    public Event()
    {
    }

    public Event(
        string title,
        string description,
        Guid venueId,
        Guid organizerId,
        DateTimeOffset eventDate,
        DateTimeOffset saleStartAt,
        DateTimeOffset saleEndAt,
        EventCategory category = EventCategory.Concert,
        string? bannerUrl = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(title);
        ArgumentException.ThrowIfNullOrWhiteSpace(description);

        if (saleStartAt >= saleEndAt)
        {
            throw new ArgumentException("Sale start date must be strictly earlier than sale end date.", nameof(saleStartAt));
        }

        if (saleEndAt > eventDate)
        {
            throw new ArgumentException("Sale end date cannot be after the event date.", nameof(saleEndAt));
        }

        Title = title;
        Description = description;
        VenueId = venueId;
        OrganizerId = organizerId;
        EventDate = eventDate;
        SaleStartAt = saleStartAt;
        SaleEndAt = saleEndAt;
        Category = category;
        BannerUrl = bannerUrl;
        Status = EventStatus.Draft;
    }

    public Event(
        Guid id,
        string title,
        string description,
        Guid venueId,
        Guid organizerId,
        DateTimeOffset eventDate,
        DateTimeOffset saleStartAt,
        DateTimeOffset saleEndAt,
        EventCategory category = EventCategory.Concert,
        string? bannerUrl = null)
        : this(title, description, venueId, organizerId, eventDate, saleStartAt, saleEndAt, category, bannerUrl)
    {
        Id = id;
    }

    public bool IsOnSale(DateTimeOffset utcNow) =>
        Status == EventStatus.OnSale && utcNow >= SaleStartAt && utcNow <= SaleEndAt;

    public void Publish()
    {
        if (Status != EventStatus.Draft)
            throw new InvalidOperationException($"Cannot publish event in status '{Status}'.");

        Status = EventStatus.Published;
        SetUpdatedAt(DateTimeOffset.UtcNow);
    }

    public void OpenSale()
    {
        if (Status != EventStatus.Published)
            throw new InvalidOperationException($"Cannot open sale for event in status '{Status}'. Event must be Published first.");

        Status = EventStatus.OnSale;
        SetUpdatedAt(DateTimeOffset.UtcNow);
    }

    public void MarkSoldOut()
    {
        if (Status != EventStatus.OnSale)
            throw new InvalidOperationException($"Cannot mark event sold out when in status '{Status}'.");

        Status = EventStatus.SoldOut;
        SetUpdatedAt(DateTimeOffset.UtcNow);
    }

    public void End()
    {
        if (Status != EventStatus.OnSale && Status != EventStatus.SoldOut)
            throw new InvalidOperationException($"Cannot end event in status '{Status}'. Only OnSale or SoldOut events can end.");

        Status = EventStatus.Ended;
        SetUpdatedAt(DateTimeOffset.UtcNow);
    }

    public void Cancel()
    {
        if (Status == EventStatus.Ended || Status == EventStatus.Cancelled)
            throw new InvalidOperationException($"Cannot cancel event in status '{Status}'.");

        Status = EventStatus.Cancelled;
        SetUpdatedAt(DateTimeOffset.UtcNow);
    }
}
