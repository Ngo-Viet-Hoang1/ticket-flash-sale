using Microsoft.EntityFrameworkCore;
using TicketFlashSale.Modules.Booking.Contracts;
using TicketFlashSale.Modules.Booking.Data;
using TicketFlashSale.Modules.Booking.Data.Entities;
using TicketFlashSale.Shared.Exceptions;

namespace TicketFlashSale.Modules.Booking.Features.CreateOrder;

internal sealed class PessimisticLockSeatHoldStrategy(BookingDbContext db) : ISeatHoldStrategy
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
        List<EventSeat> lockedSeats = new(targetSeatIds.Count);

        foreach (Guid seatId in targetSeatIds)
        {
            // Have to use .ToListAsync(ct) instead of .SingleOrDefaultAsync(ct) because EF Core wraps the FOR UPDATE query in a subquery with LIMIT 2.
            List<EventSeat> fetched = await db.EventSeats
                .FromSqlInterpolated($"""
                    SELECT * FROM booking.event_seats
                    WHERE event_id = {eventId} AND id = {seatId}
                    FOR UPDATE
                    """)
                .ToListAsync(ct);

            if (fetched.Count != 1)
            {
                throw new ConflictException(
                    "Seat.Conflict",
                    "One or more selected seats are no longer available.");
            }

            EventSeat seat = fetched[0];
            bool isClaimable = seat.Status == EventSeatStatus.Available
                || (seat.Status == EventSeatStatus.Held && seat.HeldUntil <= now);

            if (!isClaimable)
            {
                throw new ConflictException(
                    "Seat.Conflict",
                    "One or more selected seats are no longer available.");
            }

            lockedSeats.Add(seat);
        }

        foreach (EventSeat seat in lockedSeats)
        {
            seat.Hold(userId, expiresAt, orderId);
        }
    }
}