using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using TicketFlashSale.Modules.Booking.Contracts;
using TicketFlashSale.Modules.Booking.Data;
using TicketFlashSale.Shared.Exceptions;

namespace TicketFlashSale.Modules.Booking.Features.MarkOrderRefunded;

public sealed record MarkOrderRefundedCommand(Guid OrderId) : IRequest;

internal sealed class MarkOrderRefundedCommandValidator : AbstractValidator<MarkOrderRefundedCommand>
{
    public MarkOrderRefundedCommandValidator()
    {
        RuleFor(x => x.OrderId).NotEmpty().WithMessage("Order ID is required.");
    }
}

internal sealed class MarkOrderRefundedCommandHandler(BookingDbContext db, TimeProvider timeProvider)
    : IRequestHandler<MarkOrderRefundedCommand>
{
    public async Task Handle(MarkOrderRefundedCommand request, CancellationToken ct)
    {
        DateTimeOffset now = timeProvider.GetUtcNow();

        int affected = await db.Orders
            .Where(o => o.Id == request.OrderId && o.Status == OrderStatus.RefundRequired)
            .ExecuteUpdateAsync(s => s
                .SetProperty(o => o.Status, OrderStatus.Refunded)
                .SetProperty(o => o.UpdatedAt, (DateTimeOffset?)now), ct);

        if (affected > 0)
        {
            return;
        }

        OrderStatus? status = await db.Orders
            .AsNoTracking()
            .Where(o => o.Id == request.OrderId)
            .Select(o => (OrderStatus?)o.Status)
            .FirstOrDefaultAsync(ct);

        if (status is null)
        {
            throw new NotFoundException("Order.NotFound", $"Order '{request.OrderId}' was not found.");
        }

        if (status != OrderStatus.Refunded)
        {
            throw new ConflictException(
                "Order.NotRefundable",
                $"Order in status '{status}' cannot be marked as refunded.");
        }
    }
}
