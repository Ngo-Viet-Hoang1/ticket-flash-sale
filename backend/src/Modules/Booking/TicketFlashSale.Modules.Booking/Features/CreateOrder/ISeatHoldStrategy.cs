namespace TicketFlashSale.Modules.Booking.Features.CreateOrder;

internal interface ISeatHoldStrategy
{
    Task HoldSeatsAsync(
        Guid eventId,
        Guid userId,
        Guid orderId,
        IReadOnlyList<Guid> targetSeatIds,
        DateTimeOffset now,
        DateTimeOffset expiresAt,
        CancellationToken ct);
}
