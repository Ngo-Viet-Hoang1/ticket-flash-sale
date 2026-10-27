using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using TicketFlashSale.Modules.Booking.Contracts;
using TicketFlashSale.Modules.Booking.Data;
using TicketFlashSale.Modules.Booking.Data.Entities;
using TicketFlashSale.Shared.Exceptions;

namespace TicketFlashSale.Modules.Booking.Features.GetOrderPaymentInfo;

public sealed record GetOrderPaymentInfoQuery(Guid OrderId) : IRequest<OrderPaymentInfoDto>;

internal sealed class GetOrderPaymentInfoQueryValidator : AbstractValidator<GetOrderPaymentInfoQuery>
{
    public GetOrderPaymentInfoQueryValidator()
    {
        RuleFor(x => x.OrderId).NotEmpty().WithMessage("Order ID is required.");
    }
}

internal sealed class GetOrderPaymentInfoQueryHandler(BookingDbContext db, TimeProvider timeProvider)
    : IRequestHandler<GetOrderPaymentInfoQuery, OrderPaymentInfoDto>
{
    public async Task<OrderPaymentInfoDto> Handle(GetOrderPaymentInfoQuery request, CancellationToken ct)
    {
        var row = await db.Orders
            .AsNoTracking()
            .Where(o => o.Id == request.OrderId)
            .Select(o => new { o.Id, o.UserId, o.Status, o.ExpiresAt, o.TotalAmount, o.Currency })
            .FirstOrDefaultAsync(ct)
            ?? throw new NotFoundException("Order.NotFound", $"Order '{request.OrderId}' was not found.");

        OrderStatus effectiveStatus = Order.ResolveEffectiveStatus(
            row.Status,
            row.ExpiresAt,
            timeProvider.GetUtcNow());

        return new OrderPaymentInfoDto(row.Id, row.UserId, effectiveStatus, row.TotalAmount, row.Currency);
    }
}
