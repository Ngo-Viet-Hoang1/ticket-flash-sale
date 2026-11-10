using System.Diagnostics;
using System.Diagnostics.Metrics;
using TicketFlashSale.Modules.Booking.Options;

namespace TicketFlashSale.Modules.Booking.Services;

internal sealed class BookingMetrics : IDisposable
{
    internal const string SeatHoldDurationInstrumentName = "tfs_booking_seat_hold_duration_ms";
    internal const string OrderHoldConflictInstrumentName = "tfs_booking_order_hold_conflict_total";
    internal const string HoldResultSuccess = "success";
    internal const string HoldResultConflict = "conflict";
    internal const string HoldResultError = "error";
    internal const string ConflictReasonFastFail = "fast_fail";
    internal const string ConflictReasonLockOrCas = "lock_or_cas";

    private readonly Meter _meter;
    private readonly Histogram<double> _seatHoldDurationMs;
    private readonly Counter<long> _orderHoldConflictTotal;

    public BookingMetrics(IMeterFactory meterFactory)
    {
        _meter = meterFactory.Create(BookingModule.MeterName);
        _seatHoldDurationMs = _meter.CreateHistogram<double>(
            SeatHoldDurationInstrumentName,
            unit: "ms",
            description: "Duration of database seat-hold operation inside CreateOrder transaction.");
        _orderHoldConflictTotal = _meter.CreateCounter<long>(
            OrderHoldConflictInstrumentName,
            unit: "{conflict}",
            description: "Total number of seat hold conflicts by strategy and reason.");
    }

    public void RecordSeatHoldDuration(double durationMs, HoldStrategy strategy, string result)
    {
        TagList tags = new()
        {
            { "strategy", FormatStrategy(strategy) },
            { "result", result }
        };
        _seatHoldDurationMs.Record(durationMs, tags);
    }

    public void RecordOrderHoldConflict(HoldStrategy strategy, string reason)
    {
        TagList tags = new()
        {
            { "strategy", FormatStrategy(strategy) },
            { "reason", reason }
        };
        _orderHoldConflictTotal.Add(1, tags);
    }

    private static string FormatStrategy(HoldStrategy strategy) => strategy switch
    {
        HoldStrategy.AtomicCas => "atomic_cas",
        HoldStrategy.PessimisticLock => "pessimistic_lock",
        _ => strategy.ToString().ToLowerInvariant()
    };

    public void Dispose() => _meter.Dispose();
}
