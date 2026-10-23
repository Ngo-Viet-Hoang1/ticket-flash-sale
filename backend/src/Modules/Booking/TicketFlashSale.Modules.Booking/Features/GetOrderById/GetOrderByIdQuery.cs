using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using TicketFlashSale.Modules.Booking.Contracts;
using TicketFlashSale.Modules.Booking.Data;
using TicketFlashSale.Modules.Booking.Data.Entities;
using TicketFlashSale.Shared.Exceptions;

namespace TicketFlashSale.Modules.Booking.Features.GetOrderById;

public sealed record GetOrderByIdQuery(Guid OrderId, Guid CurrentUserId) : IRequest<OrderDetailsDto>;

internal sealed class GetOrderByIdQueryValidator : AbstractValidator<GetOrderByIdQuery>
{
    public GetOrderByIdQueryValidator()
    {
        RuleFor(x => x.OrderId)
            .NotEmpty()
            .WithMessage("Order ID is required.");

        RuleFor(x => x.CurrentUserId)
            .NotEmpty()
            .WithMessage("User ID is required.");
    }
}

internal sealed class GetOrderByIdQueryHandler(
    BookingDbContext db,
    TimeProvider timeProvider)
    : IRequestHandler<GetOrderByIdQuery, OrderDetailsDto>
{
    public async Task<OrderDetailsDto> Handle(GetOrderByIdQuery request, CancellationToken ct)
    {
        var order = await db.Orders
            .AsNoTracking()
            .Where(o => o.Id == request.OrderId)
            .Select(o => new
            {
                o.Id,
                o.UserId,
                o.EventId,
                o.Status,
                o.TotalAmount,
                o.Currency,
                o.ExpiresAt,
                o.CreatedAt,
                Items = o.Items
                    .OrderBy(oi => oi.SeatLabel)
                    .Select(oi => new OrderItemDto(
                        oi.EventSeatId,
                        oi.SectionName,
                        oi.SeatLabel,
                        oi.TierName,
                        oi.UnitPrice))
                    .ToList()
            })
            .FirstOrDefaultAsync(ct);

        if (order is null)
        {
            throw new NotFoundException("Order.NotFound", $"Order '{request.OrderId}' was not found.");
        }

        if (order.UserId != request.CurrentUserId)
        {
            throw new ForbiddenException(
                "Order.Forbidden",
                "You do not have permission to access this order.");
        }

        DateTimeOffset now = timeProvider.GetUtcNow();
        OrderStatus effectiveStatus = Order.ResolveEffectiveStatus(order.Status, order.ExpiresAt, now);

        return new OrderDetailsDto(
            order.Id,
            order.EventId,
            effectiveStatus,
            order.TotalAmount,
            order.Currency,
            order.ExpiresAt,
            now,
            order.CreatedAt,
            order.Items);
    }
}
