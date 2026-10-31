using System.Data;
using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using TicketFlashSale.Modules.Payments.Contracts;
using TicketFlashSale.Modules.Payments.Data;
using TicketFlashSale.Modules.Payments.Data.Entities;
using TicketFlashSale.Modules.Payments.Features.Common;
using TicketFlashSale.Modules.Payments.Services;
using TicketFlashSale.Shared.Exceptions;

namespace TicketFlashSale.Modules.Payments.Features.RecordRefund;

public sealed record RecordRefundCommand(Guid OrderId, string? Reason) : IRequest<RefundDto>;

internal sealed class RecordRefundCommandValidator : AbstractValidator<RecordRefundCommand>
{
    public RecordRefundCommandValidator()
    {
        RuleFor(x => x.OrderId).NotEmpty().WithMessage("Order ID is required.");
        RuleFor(x => x.Reason).MaximumLength(256).WithMessage("Reason must not exceed 256 characters.");
    }
}

internal sealed class RecordRefundCommandHandler(
    PaymentsDbContext db,
    IPaymentGateway gateway,
    TimeProvider timeProvider)
    : IRequestHandler<RecordRefundCommand, RefundDto>
{
    private const string DefaultReason = "Refund requested for unfulfilled order";

    public async Task<RefundDto> Handle(RecordRefundCommand request, CancellationToken ct)
    {
        Refund? existing = await db.Refunds.AsNoTracking().FirstOrDefaultAsync(r => r.OrderId == request.OrderId, ct);
        if (existing is not null)
        {
            return PaymentsMapper.ToRefundDto(existing);
        }

        PaymentTransaction payment = await db.PaymentTransactions
            .AsNoTracking()
            .Where(p => p.OrderId == request.OrderId && p.Status == PaymentStatus.Succeeded)
            .FirstOrDefaultAsync(ct)
            ?? throw new NotFoundException(
                "Payment.NotFound", $"No successful payment found for order '{request.OrderId}'.");

        string reason = string.IsNullOrWhiteSpace(request.Reason) ? DefaultReason : request.Reason.Trim();
        GatewayRefundResult gatewayResult = await gateway.RefundAsync(
            payment.ProviderTransactionId, payment.Amount, payment.Currency, reason, ct);

        DateTimeOffset now = timeProvider.GetUtcNow();
        Refund refund = new(
            payment.Id, payment.OrderId, payment.Amount, payment.Currency, reason, gatewayResult.ProviderRefundId);

        await using IDbContextTransaction tx =
            await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct);
        try
        {
            db.Refunds.Add(refund);
            await db.SaveChangesAsync(ct);

            int affected = await db.PaymentTransactions
                .Where(p => p.Id == payment.Id && p.Status == PaymentStatus.Succeeded)
                .ExecuteUpdateAsync(s => s
                    .SetProperty(p => p.Status, PaymentStatus.Refunded)
                    .SetProperty(p => p.UpdatedAt, (DateTimeOffset?)now), ct);

            if (affected != 1)
            {
                throw new ConflictException("Payment.AlreadyFinalized", "Payment is no longer refundable.");
            }

            await tx.CommitAsync(ct);
            return PaymentsMapper.ToRefundDto(refund);
        }
        catch (Exception ex) when (PostgresErrors.IsUniqueViolation(ex))
        {
            await tx.RollbackAsync(CancellationToken.None);
            db.ChangeTracker.Clear();

            Refund concurrent = await db.Refunds.AsNoTracking()
                .FirstAsync(r => r.OrderId == request.OrderId, ct);
            return PaymentsMapper.ToRefundDto(concurrent);
        }
        catch
        {
            await tx.RollbackAsync(CancellationToken.None);
            throw;
        }
    }
}
