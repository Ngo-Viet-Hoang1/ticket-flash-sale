namespace TicketFlashSale.Modules.Events.Contracts;

public sealed record EventSummaryDto(
    Guid Id,
    string Title,
    string? BannerUrl,
    VenueSummaryDto Venue,
    EventStatus Status,
    EventCategory Category,
    DateTimeOffset EventDate,
    DateTimeOffset? SaleStartAt,
    decimal? StartingPrice,
    string Currency);

public sealed record VenueSummaryDto(
    string Name,
    string City);
