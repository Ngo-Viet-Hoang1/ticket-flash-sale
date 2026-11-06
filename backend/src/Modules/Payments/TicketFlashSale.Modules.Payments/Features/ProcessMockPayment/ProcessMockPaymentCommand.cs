using MediatR;
using Microsoft.EntityFrameworkCore;
using TicketFlashSale.Modules.Payments.Contracts;
using TicketFlashSale.Modules.Payments.Data;
using TicketFlashSale.Modules.Payments.Data.Entities;
using TicketFlashSale.Modules.Payments.Features.Common;
using TicketFlashSale.Modules.Payments.Options;
using TicketFlashSale.Modules.Payments.Services;
using TicketFlashSale.Shared.Exceptions;

namespace TicketFlashSale.Modules.Payments.Features.ProcessMockPayment;

public sealed record ProcessMockPaymentCommand(
    Guid OrderId,
    Guid UserId,
    decimal Amount,
    string Currency,
    PaymentStatus Outcome,
    string? FailureReason) : IRequest<PaymentRecordDto>;

internal sealed class ProcessMockPaymentCommandHandler(PaymentsDbContext db)
    : IRequestHandler<ProcessMockPaymentCommand, PaymentRecordDto>
{
    public async Task<PaymentRecordDto> Handle(ProcessMockPaymentCommand request, CancellationToken ct)
    {
        PaymentTransaction? existing = await FindSucceededAsync(request.OrderId, ct);
        if (existing is not null)
        {
            return PaymentsMapper.ToPaymentRecordDto(existing);
        }

        PaymentStatus status = request.Outcome;
        bool isSucceeded = status == PaymentStatus.Succeeded;
        string? providerTransactionId = isSucceeded ? $"mock_txn_{Guid.CreateVersion7():N}" : null;
        string? failureReason = isSucceeded
            ? null
            : (string.IsNullOrWhiteSpace(request.FailureReason)
                ? "Simulated payment failure."
                : request.FailureReason.Trim());

        PaymentTransaction payment = new(
            request.OrderId,
            request.UserId,
            PaymentsOptions.MockPayProvider,
            request.Amount,
            request.Currency,
            status,
            providerTransactionId,
            failureReason);

        db.PaymentTransactions.Add(payment);

        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (PostgresErrors.IsUniqueViolation(ex))
        {
            db.ChangeTracker.Clear();

            PaymentTransaction? winner = await FindSucceededAsync(request.OrderId, ct);
            if (winner is not null)
            {
                return PaymentsMapper.ToPaymentRecordDto(winner);
            }

            throw new ConflictException("Order.NotPayable", "Order already has a succeeded payment.");
        }

        return PaymentsMapper.ToPaymentRecordDto(payment);
    }

    private Task<PaymentTransaction?> FindSucceededAsync(Guid orderId, CancellationToken ct) =>
        db.PaymentTransactions
            .AsNoTracking()
            .FirstOrDefaultAsync(p => p.OrderId == orderId && p.Status == PaymentStatus.Succeeded, ct);
}
