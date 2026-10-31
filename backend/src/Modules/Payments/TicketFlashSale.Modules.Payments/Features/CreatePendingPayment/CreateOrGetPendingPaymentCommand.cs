using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using TicketFlashSale.Modules.Payments.Contracts;
using TicketFlashSale.Modules.Payments.Data;
using TicketFlashSale.Modules.Payments.Data.Entities;
using TicketFlashSale.Modules.Payments.Features.Common;
using TicketFlashSale.Modules.Payments.Options;
using TicketFlashSale.Modules.Payments.Services;
using TicketFlashSale.Shared.Exceptions;

namespace TicketFlashSale.Modules.Payments.Features.CreatePendingPayment;

public sealed record CreateOrGetPendingPaymentCommand(
    Guid OrderId,
    Guid UserId,
    decimal Amount,
    string Currency) : IRequest<PaymentTransactionSummaryDto>;

internal sealed class CreateOrGetPendingPaymentCommandValidator : AbstractValidator<CreateOrGetPendingPaymentCommand>
{
    public CreateOrGetPendingPaymentCommandValidator()
    {
        RuleFor(x => x.OrderId).NotEmpty().WithMessage("Order ID is required.");
        RuleFor(x => x.UserId).NotEmpty().WithMessage("User ID is required.");
        RuleFor(x => x.Amount).GreaterThanOrEqualTo(0).WithMessage("Amount must not be negative.");
        RuleFor(x => x.Currency).NotEmpty().Length(3).WithMessage("Currency must be a 3-letter code.");
    }
}

internal sealed class CreateOrGetPendingPaymentCommandHandler(
    PaymentsDbContext db,
    IPaymentGateway gateway,
    IOptions<PaymentsOptions> options)
    : IRequestHandler<CreateOrGetPendingPaymentCommand, PaymentTransactionSummaryDto>
{
    public async Task<PaymentTransactionSummaryDto> Handle(
        CreateOrGetPendingPaymentCommand request,
        CancellationToken ct)
    {
        PaymentTransactionSummaryDto? existing = await FindReusableAsync(request.OrderId, ct);
        if (existing is not null)
        {
            return existing;
        }

        GatewaySession session = await gateway.CreateSessionAsync(
            request.OrderId, request.Amount, request.Currency, ct);

        PaymentTransaction payment = new(
            request.OrderId,
            request.UserId,
            options.Value.Provider,
            request.Amount,
            request.Currency,
            session.ProviderTransactionId);

        db.PaymentTransactions.Add(payment);

        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (PostgresErrors.IsUniqueViolation(ex))
        {
            db.ChangeTracker.Clear();
            return await FindReusableAsync(request.OrderId, ct) ?? throw new ConflictException("Order.NotPayable", "Order is not payable.");
        }

        return PaymentsMapper.ToPaymentSummaryDto(payment);
    }

    private async Task<PaymentTransactionSummaryDto?> FindReusableAsync(Guid orderId, CancellationToken ct)
    {
        PaymentTransaction? payment = await db.PaymentTransactions
            .AsNoTracking()
            .Where(p => p.OrderId == orderId
                     && (p.Status == PaymentStatus.Pending
                         || p.Status == PaymentStatus.Succeeded
                         || p.Status == PaymentStatus.Refunded))
            .FirstOrDefaultAsync(ct);

        if (payment is null)
        {
            return null;
        }

        if (payment.Status != PaymentStatus.Pending)
        {
            throw new ConflictException("Order.NotPayable", "Order has already been paid or refunded.");
        }

        return PaymentsMapper.ToPaymentSummaryDto(payment);
    }
}
