using System.Data;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using TicketFlashSale.Modules.Booking.Contracts;
using TicketFlashSale.Modules.Booking.Data;
using TicketFlashSale.Modules.Booking.Data.Entities;
using TicketFlashSale.Shared.Exceptions;

namespace TicketFlashSale.Modules.Booking.Features.CancelOrder;

public sealed record CancelOrderCommand(Guid OrderId, Guid CurrentUserId) : IRequest;

internal sealed class CancelOrderCommandHandler(
    BookingDbContext db,
    TimeProvider timeProvider)
    : IRequestHandler<CancelOrderCommand>
{
    public async Task Handle(CancelOrderCommand request, CancellationToken ct)
    {
        DateTimeOffset now = timeProvider.GetUtcNow();

        await using IDbContextTransaction tx =
            await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct);
        try
        {
            Order? order = await db.Orders
                .FromSqlInterpolated($"SELECT * FROM booking.orders WHERE id = {request.OrderId} FOR UPDATE")
                .AsNoTracking()
                .FirstOrDefaultAsync(ct);

            if (order is null)
            {
                throw new NotFoundException("Order.NotFound", $"Order '{request.OrderId}' was not found.");
            }

            if (order.UserId != request.CurrentUserId)
            {
                throw new ForbiddenException(
                    "Order.Forbidden",
                    "You do not have permission to cancel this order.");
            }

            if (order.Status != OrderStatus.Pending)
            {
                throw new ConflictException(
                    "Order.CannotCancel",
                    $"Order in status '{order.Status}' cannot be cancelled.");
            }

            if (order.ExpiresAt <= now)
            {
                throw new ConflictException(
                    "Order.Expired",
                    "Order has already expired and cannot be cancelled.");
            }

            await db.Orders
                .Where(o => o.Id == request.OrderId)
                .ExecuteUpdateAsync(s => s
                    .SetProperty(o => o.Status, OrderStatus.Cancelled)
                    .SetProperty(o => o.UpdatedAt, (DateTimeOffset?)now), ct);

            await db.EventSeats
                .Where(es => es.CurrentOrderId == request.OrderId
                          && es.Status == EventSeatStatus.Held)
                .ExecuteUpdateAsync(s => s
                    .SetProperty(es => es.Status, EventSeatStatus.Available)
                    .SetProperty(es => es.OwnerUserId, (Guid?)null)
                    .SetProperty(es => es.HeldUntil, (DateTimeOffset?)null)
                    .SetProperty(es => es.CurrentOrderId, (Guid?)null)
                    .SetProperty(es => es.UpdatedAt, (DateTimeOffset?)now), ct);

            await tx.CommitAsync(ct);
        }
        catch
        {
            await tx.RollbackAsync(CancellationToken.None);
            throw;
        }
    }
}
