namespace TicketFlashSale.Modules.Booking.Contracts;

public sealed record BookingSeatBlueprintDto(
    Guid SeatId,
    Guid SectionId,
    string SectionName,
    string RowLabel,
    int SeatNumber,
    Guid TicketTierId,
    string TierName,
    decimal UnitPrice);

public sealed record BookingEventSeedInputDto(
    Guid EventId,
    SaleWindowStatus Status,
    string Currency,
    DateTimeOffset SaleStartAt,
    DateTimeOffset SaleEndAt,
    DateTimeOffset EventDate,
    IReadOnlyList<BookingSeatBlueprintDto> Seats);
