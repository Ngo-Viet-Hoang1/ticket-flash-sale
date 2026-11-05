using TicketFlashSale.Modules.Booking.Contracts;
using TicketFlashSale.Modules.Events.Contracts;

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
    EventBriefDto? Event);

public sealed record OrderSummaryResponse(
    Guid OrderId,
    Guid EventId,
    OrderStatus Status,
    decimal TotalAmount,
    string Currency,
    int SeatCount,
    DateTimeOffset ExpiresAt,
    DateTimeOffset CreatedAt,
    EventBriefDto? Event);
