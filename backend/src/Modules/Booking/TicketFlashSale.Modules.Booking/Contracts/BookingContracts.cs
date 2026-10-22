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

public sealed record CreateOrderRequest(
    Guid EventId,
    IReadOnlyList<Guid> EventSeatIds);

public sealed record OrderItemDto(
    Guid EventSeatId,
    string SectionName,
    string SeatLabel,
    string TierName,
    decimal UnitPrice);

public sealed record OrderDetailsDto(
    Guid OrderId,
    Guid EventId,
    OrderStatus Status,
    decimal TotalAmount,
    string Currency,
    DateTimeOffset ExpiresAt,
    DateTimeOffset ServerTime,
    DateTimeOffset CreatedAt,
    IReadOnlyList<OrderItemDto> Items);

public sealed record OrderSummaryDto(
    Guid OrderId,
    Guid EventId,
    OrderStatus Status,
    decimal TotalAmount,
    string Currency,
    int SeatCount,
    DateTimeOffset ExpiresAt,
    DateTimeOffset CreatedAt);
