using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using TicketFlashSale.Modules.Payments.Contracts;
using TicketFlashSale.Modules.Payments.Data;
using TicketFlashSale.Shared.Exceptions;

namespace TicketFlashSale.Modules.Payments.Features.GetPaymentById;

public sealed record GetPaymentByIdQuery(Guid PaymentId) : IRequest<PaymentDetailsDto>;

internal sealed class GetPaymentByIdQueryValidator : AbstractValidator<GetPaymentByIdQuery>
{
    public GetPaymentByIdQueryValidator()
    {
        RuleFor(x => x.PaymentId).NotEmpty().WithMessage("Payment ID is required.");
    }
}

internal sealed class GetPaymentByIdQueryHandler(PaymentsDbContext db)
    : IRequestHandler<GetPaymentByIdQuery, PaymentDetailsDto>
{
    public async Task<PaymentDetailsDto> Handle(GetPaymentByIdQuery request, CancellationToken ct)
    {
        PaymentDetailsDto? dto = await db.PaymentTransactions
            .AsNoTracking()
            .Where(p => p.Id == request.PaymentId)
            .Select(p => new PaymentDetailsDto(
                p.Id, p.OrderId, p.UserId, p.Provider, p.Amount, p.Currency, p.Status))
            .FirstOrDefaultAsync(ct);

        return dto ?? throw new NotFoundException("Payment.NotFound", $"Payment '{request.PaymentId}' was not found.");
    }
}
