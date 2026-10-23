using System.Data;
using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using TicketFlashSale.Modules.Booking.Contracts;
using TicketFlashSale.Modules.Booking.Data;
using TicketFlashSale.Shared.Exceptions;

namespace TicketFlashSale.Modules.Booking.Features.CancelOrder;

public sealed record CancelOrderCommand(Guid OrderId, Guid CurrentUserId) : IRequest;

internal sealed class CancelOrderCommandValidator : AbstractValidator<CancelOrderCommand>
{
    public CancelOrderCommandValidator()
    {
        RuleFor(x => x.OrderId)
            .NotEmpty()
            .WithMessage("Order ID is required.");

        RuleFor(x => x.CurrentUserId)
            .NotEmpty()
            .WithMessage("User ID is required.");
    }
}

internal sealed class CancelOrderCommandHandler(
    BookingDbContext db,
    TimeProvider timeProvider)
    : IRequestHandler<CancelOrderCommand>
{
    public async Task Handle(CancelOrderCommand request, CancellationToken ct)
    {
        DateTimeOffset now = timeProvider.GetUtcNow();

        var order = await db.Orders
            .AsNoTracking()
            .Where(o => o.Id == request.OrderId)
            .Select(o => new { o.UserId, o.Status, o.ExpiresAt })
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

        await using IDbContextTransaction tx =
            await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct);
        try
        {
            int updatedOrders = await db.Orders
                .Where(o => o.Id == request.OrderId
                         && o.UserId == request.CurrentUserId
                         && o.Status == OrderStatus.Pending
                         && o.ExpiresAt > now)
                .ExecuteUpdateAsync(s => s
                    .SetProperty(o => o.Status, OrderStatus.Cancelled)
                    .SetProperty(o => o.UpdatedAt, (DateTimeOffset?)now), ct);

            if (updatedOrders == 0)
            {
                var latest = await db.Orders
                    .AsNoTracking()
                    .Where(o => o.Id == request.OrderId)
                    .Select(o => new { o.Status })
                    .FirstOrDefaultAsync(ct);

                if (latest is null)
                {
                    throw new NotFoundException("Order.NotFound", $"Order '{request.OrderId}' was not found.");
                }

                if (latest.Status != OrderStatus.Pending)
                {
                    throw new ConflictException(
                        "Order.CannotCancel",
                        $"Order in status '{latest.Status}' cannot be cancelled.");
                }

                throw new ConflictException(
                    "Order.Expired",
                    "Order has already expired and cannot be cancelled.");
            }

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
