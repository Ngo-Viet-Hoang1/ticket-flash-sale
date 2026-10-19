using TicketFlashSale.Modules.Booking.Contracts;
using TicketFlashSale.Modules.Events.Contracts;

namespace TicketFlashSale.API.Contracts;

public sealed record EventDetailsDto(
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
    IReadOnlyList<SectionOverviewDto> Sections);

public sealed record SectionOverviewDto(
    Guid SectionId,
    string SectionName,
    int AvailableSeats,
    decimal? StartingPrice);

public sealed record SectionSeatMapDto(
    Guid SectionId,
    string SectionName,
    IReadOnlyList<SeatItemDto> Seats);
