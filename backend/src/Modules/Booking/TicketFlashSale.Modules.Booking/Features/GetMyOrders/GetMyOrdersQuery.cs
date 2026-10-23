using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using TicketFlashSale.Modules.Booking.Contracts;
using TicketFlashSale.Modules.Booking.Data;
using TicketFlashSale.Modules.Booking.Data.Entities;
using TicketFlashSale.Shared.Pagination;

namespace TicketFlashSale.Modules.Booking.Features.GetMyOrders;

public sealed record GetMyOrdersQuery(
    Guid UserId,
    OrderStatus? Status = null,
    int PageNumber = 1,
    int PageSize = 20) : IRequest<SliceResult<OrderSummaryDto>>;

internal sealed class GetMyOrdersQueryValidator : AbstractValidator<GetMyOrdersQuery>
{
    public GetMyOrdersQueryValidator()
    {
        RuleFor(x => x.UserId)
            .NotEmpty()
            .WithMessage("User ID is required.");

        RuleFor(x => x.Status)
            .IsInEnum()
            .When(x => x.Status.HasValue)
            .WithMessage("Invalid order status filter.");
    }
}

internal sealed class GetMyOrdersQueryHandler(
    BookingDbContext db,
    TimeProvider timeProvider)
    : IRequestHandler<GetMyOrdersQuery, SliceResult<OrderSummaryDto>>
{
    public async Task<SliceResult<OrderSummaryDto>> Handle(
        GetMyOrdersQuery request,
        CancellationToken ct)
    {
        DateTimeOffset now = timeProvider.GetUtcNow();

        IQueryable<Order> query = db.Orders
            .AsNoTracking()
            .Where(o => o.UserId == request.UserId);

        if (request.Status.HasValue)
        {
            query = request.Status.Value switch
            {
                OrderStatus.Pending => query.Where(o =>
                    o.Status == OrderStatus.Pending && o.ExpiresAt > now),
                OrderStatus.Expired => query.Where(o =>
                    o.Status == OrderStatus.Expired ||
                    (o.Status == OrderStatus.Pending && o.ExpiresAt <= now)),
                _ => query.Where(o => o.Status == request.Status.Value)
            };
        }

        return await query
            .OrderByDescending(o => o.CreatedAt)
            .ThenByDescending(o => o.Id)
            .Select(o => new OrderSummaryDto(
                o.Id,
                o.EventId,
                o.Status == OrderStatus.Pending && o.ExpiresAt <= now
                    ? OrderStatus.Expired
                    : o.Status,
                o.TotalAmount,
                o.Currency,
                o.Items.Count,
                o.ExpiresAt,
                o.CreatedAt))
            .ToSliceResultAsync(request.PageNumber, request.PageSize, ct);
    }
}
