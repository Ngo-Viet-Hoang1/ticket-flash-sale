using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using TicketFlashSale.Modules.Payments.Contracts;
using TicketFlashSale.Modules.Payments.Data;
using TicketFlashSale.Modules.Payments.Data.Entities;
using TicketFlashSale.Modules.Payments.Features.Common;

namespace TicketFlashSale.Modules.Payments.Features.GetRefundByOrderId;

public sealed record GetRefundByOrderIdQuery(Guid OrderId) : IRequest<RefundDto?>;

internal sealed class GetRefundByOrderIdQueryValidator : AbstractValidator<GetRefundByOrderIdQuery>
{
    public GetRefundByOrderIdQueryValidator()
    {
        RuleFor(x => x.OrderId).NotEmpty().WithMessage("Order ID is required.");
    }
}

internal sealed class GetRefundByOrderIdQueryHandler(PaymentsDbContext db)
    : IRequestHandler<GetRefundByOrderIdQuery, RefundDto?>
{
    public async Task<RefundDto?> Handle(GetRefundByOrderIdQuery request, CancellationToken ct)
    {
        Refund? refund = await db.Refunds
            .AsNoTracking()
            .FirstOrDefaultAsync(r => r.OrderId == request.OrderId, ct);

        return refund is null ? null : PaymentsMapper.ToRefundDto(refund);
    }
}
