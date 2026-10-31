using FluentValidation;
using MediatR;
using TicketFlashSale.Modules.Payments.Contracts;
using TicketFlashSale.Modules.Payments.Data;
using TicketFlashSale.Modules.Payments.Features.Common;

namespace TicketFlashSale.Modules.Payments.Features.CompleteWebhookProcessing;

public sealed record CompleteWebhookProcessingCommand(Guid WebhookEventId, WebhookOutcome Outcome) : IRequest;

internal sealed class CompleteWebhookProcessingCommandValidator : AbstractValidator<CompleteWebhookProcessingCommand>
{
    public CompleteWebhookProcessingCommandValidator()
    {
        RuleFor(x => x.WebhookEventId).NotEmpty().WithMessage("Webhook event ID is required.");
        RuleFor(x => x.Outcome).IsInEnum();
    }
}

internal sealed class CompleteWebhookProcessingCommandHandler(PaymentsDbContext db, TimeProvider timeProvider)
    : IRequestHandler<CompleteWebhookProcessingCommand>
{
    public Task Handle(CompleteWebhookProcessingCommand request, CancellationToken ct) =>
        WebhookCompletionHelper.MarkProcessedAsync(
            db, request.WebhookEventId, request.Outcome, timeProvider.GetUtcNow(), ct);
}
