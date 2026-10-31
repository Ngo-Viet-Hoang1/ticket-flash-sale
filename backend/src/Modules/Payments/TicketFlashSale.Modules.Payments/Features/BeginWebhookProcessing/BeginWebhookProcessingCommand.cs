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

namespace TicketFlashSale.Modules.Payments.Features.BeginWebhookProcessing;

public sealed record BeginWebhookProcessingCommand(PaymentWebhookRequest Payload) : IRequest<WebhookProcessingState>;

internal sealed class BeginWebhookProcessingCommandValidator : AbstractValidator<BeginWebhookProcessingCommand>
{
    public BeginWebhookProcessingCommandValidator()
    {
        RuleFor(x => x.Payload).NotNull().WithMessage("Webhook payload is required.");

        When(x => x.Payload is not null, () =>
        {
            RuleFor(x => x.Payload.Provider).NotEmpty().MaximumLength(32);
            RuleFor(x => x.Payload.ProviderEventId).NotEmpty().MaximumLength(128);
            RuleFor(x => x.Payload.EventType).NotEmpty().MaximumLength(64);
            RuleFor(x => x.Payload.PaymentId).NotEmpty().WithMessage("Payment ID is required.");
            RuleFor(x => x.Payload.OrderId).NotEmpty().WithMessage("Order ID is required.");
            RuleFor(x => x.Payload.Amount).GreaterThanOrEqualTo(0).WithMessage("Amount must not be negative.");
            RuleFor(x => x.Payload.Currency).NotEmpty().Length(3).WithMessage("Currency must be a 3-letter code.");
            RuleFor(x => x.Payload.FailureReason).MaximumLength(256);
        });
    }
}

internal sealed class BeginWebhookProcessingCommandHandler(PaymentsDbContext db, TimeProvider timeProvider)
    : IRequestHandler<BeginWebhookProcessingCommand, WebhookProcessingState>
{
    public async Task<WebhookProcessingState> Handle(BeginWebhookProcessingCommand request, CancellationToken ct)
    {
        PaymentWebhookRequest input = request.Payload;

        var existing = await FindEventAsync(input, ct);
        if (existing is { ProcessingStatus: WebhookProcessingStatus.Processed })
        {
            return await DuplicateStateAsync(existing, input, ct);
        }

        PaymentTransaction payment = await db.PaymentTransactions
            .AsNoTracking()
            .FirstOrDefaultAsync(p => p.Id == input.PaymentId, ct)
            ?? throw new NotFoundException("Payment.NotFound", $"Payment '{input.PaymentId}' was not found.");

        EnsureMatches(payment, input);

        Guid webhookEventId;
        if (existing is not null)
        {
            webhookEventId = existing.Id;
        }
        else
        {
            WebhookEvent webhookEvent = new(
                input.Provider, input.ProviderEventId, input.EventType, payment.Id, payment.OrderId);
            db.WebhookEvents.Add(webhookEvent);

            try
            {
                await db.SaveChangesAsync(ct);
                webhookEventId = webhookEvent.Id;
            }
            catch (DbUpdateException ex) when (PostgresErrors.IsUniqueViolation(ex))
            {
                db.ChangeTracker.Clear();
                var concurrent = await FindEventAsync(input, ct)
                    ?? throw new ConflictException("Payment.AlreadyFinalized", "Webhook event conflict.");
                if (concurrent.ProcessingStatus == WebhookProcessingStatus.Processed)
                {
                    return await DuplicateStateAsync(concurrent, input, ct);
                }

                webhookEventId = concurrent.Id;
            }
        }

        return await ApplyTransitionAsync(webhookEventId, payment, input, ct);
    }

    private async Task<WebhookProcessingState> ApplyTransitionAsync(
        Guid webhookEventId,
        PaymentTransaction payment,
        PaymentWebhookRequest input,
        CancellationToken ct)
    {
        DateTimeOffset now = timeProvider.GetUtcNow();

        await using IDbContextTransaction tx =
            await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct);
        try
        {
            (PaymentStatus finalStatus, WebhookOutcome? outcome, bool requiresConfirmation) =
                await ApplyPaymentStatusTransitionAsync(payment.Id, input, now, ct);

            if (outcome.HasValue)
            {
                await WebhookCompletionHelper.MarkProcessedAsync(db, webhookEventId, outcome.Value, now, ct);
            }

            await tx.CommitAsync(ct);

            return new WebhookProcessingState(
                webhookEventId, payment.Id, payment.OrderId, finalStatus, false, outcome, requiresConfirmation);
        }
        catch (Exception ex) when (PostgresErrors.IsUniqueViolation(ex))
        {
            await tx.RollbackAsync(CancellationToken.None);
            throw new ConflictException(
                "Payment.AlreadyFinalized", "Order already has a finalized payment transaction.");
        }
        catch
        {
            await tx.RollbackAsync(CancellationToken.None);
            throw;
        }
    }

    private async Task<(PaymentStatus FinalStatus, WebhookOutcome? Outcome, bool RequiresConfirmation)>
        ApplyPaymentStatusTransitionAsync(
            Guid paymentId,
            PaymentWebhookRequest input,
            DateTimeOffset now,
            CancellationToken ct)
    {
        bool isSuccess = input.EventType == PaymentWebhookEventTypes.PaymentSucceeded;
        bool isFailure = input.EventType == PaymentWebhookEventTypes.PaymentFailed;

        PaymentStatus current = await db.PaymentTransactions
            .Where(p => p.Id == paymentId)
            .Select(p => p.Status)
            .SingleAsync(ct);

        if (!isSuccess && !isFailure)
        {
            return (current, WebhookOutcome.Ignored, false);
        }

        PaymentStatus target = isSuccess ? PaymentStatus.Succeeded : PaymentStatus.Failed;
        if (current == target)
        {
            // Idempotent replay of an already applied transition.
            return (current, isSuccess ? null : WebhookOutcome.PaymentFailed, isSuccess);
        }

        if (!PaymentTransaction.CanTransition(current, target))
        {
            return (current, WebhookOutcome.Ignored, false);
        }

        int affected = await db.PaymentTransactions
            .Where(p => p.Id == paymentId && p.Status == current)
            .ExecuteUpdateAsync(s => s
                .SetProperty(p => p.Status, target)
                .SetProperty(p => p.FailureReason, isSuccess ? null : input.FailureReason)
                .SetProperty(p => p.UpdatedAt, (DateTimeOffset?)now), ct);

        if (affected != 1)
        {
            PaymentStatus latest = await db.PaymentTransactions
                .Where(p => p.Id == paymentId)
                .Select(p => p.Status)
                .SingleAsync(ct);
            if (latest != target)
            {
                throw new ConflictException("Payment.AlreadyFinalized", "Payment was concurrently finalized.");
            }
        }

        return (target, isSuccess ? null : WebhookOutcome.PaymentFailed, isSuccess);
    }

    private static void EnsureMatches(PaymentTransaction payment, PaymentWebhookRequest input)
    {
        if (payment.OrderId != input.OrderId
            || payment.Amount != input.Amount
            || !string.Equals(payment.Currency, input.Currency, StringComparison.OrdinalIgnoreCase)
            || !string.Equals(payment.Provider, input.Provider, StringComparison.Ordinal))
        {
            throw new BusinessRuleException(
                "Payment.AmountMismatch",
                "Webhook order, provider, amount or currency does not match the payment transaction.");
        }
    }

    private async Task<WebhookProcessingState> DuplicateStateAsync(
        WebhookEventRow existing,
        PaymentWebhookRequest input,
        CancellationToken ct)
    {
        Guid paymentId = existing.PaymentTransactionId ?? input.PaymentId;
        PaymentStatus status = await db.PaymentTransactions
            .AsNoTracking()
            .Where(p => p.Id == paymentId)
            .Select(p => p.Status)
            .FirstOrDefaultAsync(ct);

        return new WebhookProcessingState(
            existing.Id, paymentId, existing.OrderId, status, true, existing.Outcome, false);
    }

    private Task<WebhookEventRow?> FindEventAsync(PaymentWebhookRequest input, CancellationToken ct) =>
        db.WebhookEvents
            .AsNoTracking()
            .Where(w => w.Provider == input.Provider && w.ProviderEventId == input.ProviderEventId)
            .Select(w => new WebhookEventRow(
                w.Id, w.PaymentTransactionId, w.OrderId, w.ProcessingStatus, w.Outcome))
            .FirstOrDefaultAsync(ct);

    private sealed record WebhookEventRow(
        Guid Id,
        Guid? PaymentTransactionId,
        Guid OrderId,
        WebhookProcessingStatus ProcessingStatus,
        WebhookOutcome? Outcome);
}
