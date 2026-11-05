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

public enum ConfirmOrderOutcome
{
    Confirmed = 0,
    AlreadyPaid = 1,
    RefundRequired = 2,
    AlreadyRefunded = 3
}

public sealed record ConfirmOrderResult(
    Guid OrderId,
    ConfirmOrderOutcome Outcome,
    OrderStatus OrderStatus);

public sealed record TicketSummaryDto(
    Guid TicketId,
    Guid EventId,
    string TicketCode,
    TicketStatus Status,
    string SectionName,
    string RowLabel,
    int SeatNumber,
    string TierName,
    decimal UnitPrice,
    string Currency);

public sealed record TicketDetailsDto(
    Guid TicketId,
    Guid EventId,
    string TicketCode,
    TicketStatus Status,
    string SectionName,
    string RowLabel,
    int SeatNumber,
    string TierName,
    decimal UnitPrice,
    string Currency,
    string QrPayload);
