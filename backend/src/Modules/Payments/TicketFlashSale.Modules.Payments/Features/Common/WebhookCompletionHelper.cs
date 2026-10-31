using Microsoft.EntityFrameworkCore;
using TicketFlashSale.Modules.Payments.Contracts;
using TicketFlashSale.Modules.Payments.Data;
using TicketFlashSale.Modules.Payments.Data.Entities;

namespace TicketFlashSale.Modules.Payments.Features.Common;

internal static class WebhookCompletionHelper
{
    internal static Task MarkProcessedAsync(
        PaymentsDbContext db,
        Guid webhookEventId,
        WebhookOutcome outcome,
        DateTimeOffset now,
        CancellationToken ct) =>
        db.WebhookEvents
            .Where(w => w.Id == webhookEventId && w.ProcessingStatus == WebhookProcessingStatus.Processing)
            .ExecuteUpdateAsync(s => s
                .SetProperty(w => w.ProcessingStatus, WebhookProcessingStatus.Processed)
                .SetProperty(w => w.Outcome, (WebhookOutcome?)outcome)
                .SetProperty(w => w.ProcessedAt, (DateTimeOffset?)now)
                .SetProperty(w => w.UpdatedAt, (DateTimeOffset?)now), ct);
}
