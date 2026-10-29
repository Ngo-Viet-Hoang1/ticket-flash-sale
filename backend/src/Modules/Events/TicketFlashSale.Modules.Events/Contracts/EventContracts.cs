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

public sealed record EventCatalogDetailsDto(
    Guid Id,
    string Title,
    string Description,
    string? BannerUrl,
    EventStatus Status,
    EventCategory Category,
    DateTimeOffset EventDate,
    DateTimeOffset SaleStartAt,
    DateTimeOffset SaleEndAt,
    bool IsOnSale,
    DateTimeOffset ServerTime,
    string Currency,
    VenueDetailsDto Venue,
    IReadOnlyList<TicketTierDetailsDto> TicketTiers,
    IReadOnlyList<SectionCatalogDto> Sections);

public sealed record VenueDetailsDto(
    Guid Id,
    string Name,
    string Address,
    string City,
    int TotalCapacity);

public sealed record TicketTierDetailsDto(
    Guid Id,
    string Name,
    decimal Price,
    string? ColorCode);

public sealed record SectionCatalogDto(
    Guid SectionId,
    string SectionName,
    int Capacity);

public sealed record EventSectionInfoDto(
    Guid SectionId,
    string SectionName);

public sealed record EventBriefDto(
    Guid Id,
    string Title,
    DateTimeOffset EventDate,
    string VenueName,
    string VenueAddress);
