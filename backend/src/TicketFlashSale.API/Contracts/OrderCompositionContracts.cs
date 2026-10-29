using TicketFlashSale.Modules.Booking.Contracts;

namespace TicketFlashSale.API.Contracts;

public sealed record OrderDetailsResponse(
    Guid OrderId,
    Guid EventId,
    OrderStatus Status,
    decimal TotalAmount,
    string Currency,
    DateTimeOffset ExpiresAt,
    DateTimeOffset ServerTime,
    DateTimeOffset CreatedAt,
    IReadOnlyList<OrderItemDto> Items,
    string? EventTitle,
    DateTimeOffset? EventDate,
    string? VenueName);

public sealed record OrderSummaryResponse(
    Guid OrderId,
    Guid EventId,
    OrderStatus Status,
    decimal TotalAmount,
    string Currency,
    int SeatCount,
    DateTimeOffset ExpiresAt,
    DateTimeOffset CreatedAt,
    string? EventTitle,
    DateTimeOffset? EventDate,
    string? VenueName);
