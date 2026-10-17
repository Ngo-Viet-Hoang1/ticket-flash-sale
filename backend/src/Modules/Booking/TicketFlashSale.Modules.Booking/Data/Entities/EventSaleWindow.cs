using TicketFlashSale.Modules.Booking.Contracts;
using TicketFlashSale.Shared.Primitives;

namespace TicketFlashSale.Modules.Booking.Data.Entities;

internal sealed class EventSaleWindow : IAuditableEntity
{
    public Guid EventId { get; private set; }
    public SaleWindowStatus Status { get; private set; }
    public DateTimeOffset SaleStartAt { get; private set; }
    public DateTimeOffset SaleEndAt { get; private set; }
    public DateTimeOffset EventDate { get; private set; }
    public string Currency { get; private set; } = "USD";
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset? UpdatedAt { get; private set; }

    private EventSaleWindow()
    {
    }

    public EventSaleWindow(
        Guid eventId,
        SaleWindowStatus status,
        DateTimeOffset saleStartAt,
        DateTimeOffset saleEndAt,
        DateTimeOffset eventDate,
        string currency = "USD")
    {
        if (eventId == Guid.Empty)
        {
            throw new ArgumentException("Event ID cannot be empty.", nameof(eventId));
        }

        if (saleStartAt >= saleEndAt)
        {
            throw new ArgumentException("Sale start date must be strictly earlier than sale end date.", nameof(saleStartAt));
        }

        if (saleEndAt > eventDate)
        {
            throw new ArgumentException("Sale end date cannot be after the event date.", nameof(saleEndAt));
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(currency);

        EventId = eventId;
        Status = status;
        SaleStartAt = saleStartAt;
        SaleEndAt = saleEndAt;
        EventDate = eventDate;
        Currency = currency.ToUpperInvariant();
    }

    public static SaleWindowStatus ResolveEffectiveStatus(
        SaleWindowStatus persistedStatus,
        DateTimeOffset utcNow,
        DateTimeOffset saleStartAt,
        DateTimeOffset saleEndAt,
        DateTimeOffset eventDate)
    {
        if (persistedStatus is SaleWindowStatus.Cancelled or SaleWindowStatus.Ended)
        {
            return persistedStatus;
        }

        if (utcNow >= eventDate)
        {
            return SaleWindowStatus.Ended;
        }

        if (persistedStatus == SaleWindowStatus.SoldOut)
        {
            return SaleWindowStatus.SoldOut;
        }

        if (utcNow < saleStartAt)
        {
            return SaleWindowStatus.Published;
        }

        if (utcNow <= saleEndAt)
        {
            return SaleWindowStatus.OnSale;
        }

        return SaleWindowStatus.Ended;
    }

    public bool IsOnSale(DateTimeOffset utcNow) =>
        ResolveEffectiveStatus(Status, utcNow, SaleStartAt, SaleEndAt, EventDate) == SaleWindowStatus.OnSale;

    public void SetCreatedAt(DateTimeOffset createdAt) => CreatedAt = createdAt;

    public void SetUpdatedAt(DateTimeOffset updatedAt) => UpdatedAt = updatedAt;
}
