using System.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using TicketFlashSale.Modules.Booking.Contracts;
using TicketFlashSale.Modules.Booking.Data;
using TicketFlashSale.Modules.Booking.Options;

namespace TicketFlashSale.Modules.Booking.Services;

internal sealed class OrderExpirationScanner(
    IServiceScopeFactory scopeFactory,
    TimeProvider timeProvider,
    IOptions<BookingOptions> options,
    ILogger<OrderExpirationScanner> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        ExpirationScannerOptions scanner = options.Value.ExpirationScanner;
        if (!scanner.Enabled)
        {
            logger.LogInformation("Order expiration scanner is disabled.");
            return;
        }

        using PeriodicTimer timer = new(TimeSpan.FromSeconds(scanner.IntervalSeconds));
        try
        {
            while (await timer.WaitForNextTickAsync(stoppingToken))
            {
                try
                {
                    await RunSweepCycleAsync(stoppingToken);
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    logger.LogError(ex, "Order expiration sweep cycle failed.");
                }
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            logger.LogDebug("OrderExpirationScanner stopped.");
        }
    }

    /// <summary>Runs one sweep cycle (adaptive drain) and returns the total number of orders expired.</summary>
    public async Task<int> RunSweepCycleAsync(CancellationToken ct)
    {
        ExpirationScannerOptions scanner = options.Value.ExpirationScanner;
        int totalExpired = 0;

        for (int batchesRun = 1; batchesRun <= scanner.MaxConsecutiveBatches; batchesRun++)
        {
            int batchCount = await ExpireBatchAsync(scanner.BatchSize, ct);
            totalExpired += batchCount;

            if (batchCount < scanner.BatchSize || batchesRun >= scanner.MaxConsecutiveBatches)
            {
                break;
            }

            await Task.Delay(scanner.AdaptiveDrainDelayMs, ct);
        }

        if (totalExpired > 0 && logger.IsEnabled(LogLevel.Information))
        {
            logger.LogInformation("Order expiration sweep expired {Count} orders.", totalExpired);
        }

        return totalExpired;
    }

    private async Task<int> ExpireBatchAsync(int batchSize, CancellationToken ct)
    {
        await using AsyncServiceScope scope = scopeFactory.CreateAsyncScope();
        BookingDbContext db = scope.ServiceProvider.GetRequiredService<BookingDbContext>();
        DateTimeOffset now = timeProvider.GetUtcNow();

        await using IDbContextTransaction tx =
            await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct);
        try
        {
            List<Guid> orderIds = await db.Database
                .SqlQuery<Guid>($"""
                    SELECT id AS "Value" FROM booking.orders
                    WHERE status = 'Pending' AND expires_at <= {now}
                    ORDER BY expires_at
                    LIMIT {batchSize}
                    FOR UPDATE SKIP LOCKED
                    """)
                .ToListAsync(ct);

            if (orderIds.Count == 0)
            {
                await tx.CommitAsync(ct);
                return 0;
            }

            await db.Orders
                .Where(o => orderIds.Contains(o.Id) && o.Status == OrderStatus.Pending)
                .ExecuteUpdateAsync(s => s
                    .SetProperty(o => o.Status, OrderStatus.Expired)
                    .SetProperty(o => o.UpdatedAt, (DateTimeOffset?)now), ct);

            await db.EventSeats
                .Where(es => es.CurrentOrderId != null
                          && orderIds.Contains(es.CurrentOrderId.Value)
                          && es.Status == EventSeatStatus.Held)
                .ExecuteUpdateAsync(s => s
                    .SetProperty(es => es.Status, EventSeatStatus.Available)
                    .SetProperty(es => es.OwnerUserId, (Guid?)null)
                    .SetProperty(es => es.HeldUntil, (DateTimeOffset?)null)
                    .SetProperty(es => es.CurrentOrderId, (Guid?)null)
                    .SetProperty(es => es.UpdatedAt, (DateTimeOffset?)now), ct);

            await tx.CommitAsync(ct);
            return orderIds.Count;
        }
        catch
        {
            await tx.RollbackAsync(CancellationToken.None);
            throw;
        }
    }
}
