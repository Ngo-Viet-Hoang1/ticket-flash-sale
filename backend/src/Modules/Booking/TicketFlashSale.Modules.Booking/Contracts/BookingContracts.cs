namespace TicketFlashSale.Modules.Booking.Contracts;

public sealed record SectionAvailabilityDto(
    Guid SectionId,
    int AvailableSeats,
    decimal? StartingPrice);

public sealed record SeatItemDto(
    Guid Id,
    string Row,
    int Number,
    decimal Price,
    EventSeatStatus Status);
