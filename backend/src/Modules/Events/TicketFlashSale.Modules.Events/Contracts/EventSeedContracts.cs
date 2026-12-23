namespace TicketFlashSale.Modules.Events.Contracts;

public enum SeedProfile
{
    Dev = 0,
    Benchmark = 1
}

public sealed record EventSeatBlueprintDto(
    Guid SeatId,
    Guid SectionId,
    string SectionName,
    string RowLabel,
    int SeatNumber,
    Guid TicketTierId,
    string TierName,
    decimal UnitPrice);

public sealed record EventSeedBlueprintDto(
    Guid EventId,
    EventStatus Status,
    string Currency,
    DateTimeOffset SaleStartAt,
    DateTimeOffset SaleEndAt,
    DateTimeOffset EventDate,
    IReadOnlyList<EventSeatBlueprintDto> Seats);
