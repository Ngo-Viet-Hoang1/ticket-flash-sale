using TicketFlashSale.Modules.Booking.Contracts;
using TicketFlashSale.Modules.Payments.Contracts;

namespace TicketFlashSale.API.Contracts;

public sealed record PayOrderResponse(
    Guid PaymentId,
    PaymentStatus PaymentStatus,
    OrderStatus OrderStatus,
    string? FailureReason);
