using Microsoft.EntityFrameworkCore;
using TicketFlashSale.Modules.Booking.Contracts;
using TicketFlashSale.Modules.Booking.Data;
using TicketFlashSale.Shared.Exceptions;

namespace TicketFlashSale.Modules.Booking.Features.CreateOrder;

internal sealed class AtomicCasSeatHoldStrategy(BookingDbContext db) : ISeatHoldStrategy
{
    public async Task HoldSeatsAsync(
        Guid eventId,
        Guid userId,
        Guid orderId,
        IReadOnlyList<Guid> targetSeatIds,
        DateTimeOffset now,
        DateTimeOffset expiresAt,
        CancellationToken ct)
    {
        foreach (Guid seatId in targetSeatIds)
        {
            int affected = await db.EventSeats
                .Where(es => es.Id == seatId
                          && es.EventId == eventId
                          && (es.Status == EventSeatStatus.Available
                              || (es.Status == EventSeatStatus.Held && es.HeldUntil <= now)))
                .ExecuteUpdateAsync(s => s
                    .SetProperty(e => e.Status, EventSeatStatus.Held)
                    .SetProperty(e => e.OwnerUserId, userId)
                    .SetProperty(e => e.HeldUntil, expiresAt)
                    .SetProperty(e => e.CurrentOrderId, orderId)
                    .SetProperty(e => e.UpdatedAt, (DateTimeOffset?)now), ct);

            if (affected == 0)
            {
                throw new ConflictException(
                    "Seat.Conflict",
                    "One or more selected seats are no longer available.");
            }
        }
    }
}
