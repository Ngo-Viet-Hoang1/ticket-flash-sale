using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using TicketFlashSale.Modules.Events.Contracts;
using TicketFlashSale.Modules.Events.Data;

namespace TicketFlashSale.Modules.Events.Services;

internal sealed class EventLifecycleSyncWorker(
    IServiceScopeFactory scopeFactory,
    TimeProvider timeProvider,
    IHostEnvironment environment,
    ILogger<EventLifecycleSyncWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (environment.IsEnvironment("IntegrationTesting"))
        {
            return;
        }

        try
        {
            await Task.Delay(TimeSpan.FromSeconds(5), stoppingToken);

            await ReconcileSafelyAsync(stoppingToken);

            using PeriodicTimer timer = new(TimeSpan.FromSeconds(60));
            while (await timer.WaitForNextTickAsync(stoppingToken))
            {
                await ReconcileSafelyAsync(stoppingToken);
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            logger.LogDebug("EventLifecycleSyncWorker stopped.");
        }
    }

    private async Task ReconcileSafelyAsync(CancellationToken ct)
    {
        try
        {
            await ReconcileAsync(ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            if (logger.IsEnabled(LogLevel.Warning))
            {
                logger.LogWarning(ex, "Failed to reconcile event lifecycle statuses.");
            }
        }
    }

    private async Task ReconcileAsync(CancellationToken ct)
    {
        await using AsyncServiceScope scope = scopeFactory.CreateAsyncScope();
        EventsDbContext db = scope.ServiceProvider.GetRequiredService<EventsDbContext>();
        DateTimeOffset now = timeProvider.GetUtcNow();

        int promoted = await db.Events
            .Where(e => e.Status == EventStatus.Published &&
                        e.SaleStartAt <= now &&
                        e.SaleEndAt >= now &&
                        e.EventDate > now)
            .ExecuteUpdateAsync(s => s
                .SetProperty(e => e.Status, EventStatus.OnSale)
                .SetProperty(e => e.UpdatedAt, now), ct);

        int ended = await db.Events
            .Where(e => (e.Status == EventStatus.Published ||
                         e.Status == EventStatus.OnSale ||
                         e.Status == EventStatus.SoldOut) &&
                        (e.EventDate <= now || (e.Status != EventStatus.SoldOut && e.SaleEndAt < now)))
            .ExecuteUpdateAsync(s => s
                .SetProperty(e => e.Status, EventStatus.Ended)
                .SetProperty(e => e.UpdatedAt, now), ct);

        if ((promoted > 0 || ended > 0) && logger.IsEnabled(LogLevel.Information))
        {
            logger.LogInformation(
                "Reconciled event lifecycle statuses: {PromotedCount} promoted to OnSale, {EndedCount} transitioned to Ended.",
                promoted,
                ended);
        }
    }
}
