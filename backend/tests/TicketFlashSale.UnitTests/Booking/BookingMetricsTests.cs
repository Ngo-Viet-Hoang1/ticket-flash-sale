using System.Diagnostics.Metrics;
using TicketFlashSale.Modules.Booking;
using TicketFlashSale.Modules.Booking.Options;
using TicketFlashSale.Modules.Booking.Services;

namespace TicketFlashSale.UnitTests.Booking;

public sealed class BookingMetricsTests
{
    [Fact]
    public void RecordSeatHoldDuration_ShouldEmitHistogramWithExpectedNameUnitAndTags()
    {
        using TestMeterFactory factory = new();
        using BookingMetrics metrics = new(factory);

        List<(string InstrumentName, string? Unit, double Value, Dictionary<string, object?> Tags)> measurements = [];
        using MeterListener listener = new();
        listener.InstrumentPublished = (instrument, meterListener) =>
        {
            if (ReferenceEquals(instrument.Meter, factory.CreatedMeter))
            {
                meterListener.EnableMeasurementEvents(instrument);
            }
        };
        listener.SetMeasurementEventCallback<double>((instrument, measurement, tags, _) =>
        {
            measurements.Add((
                instrument.Name,
                instrument.Unit,
                measurement,
                tags.ToArray().ToDictionary(kv => kv.Key, kv => kv.Value)));
        });
        listener.Start();

        factory.CreatedMeter.Should().NotBeNull();
        factory.CreatedMeter!.Name.Should().Be(BookingModule.MeterName);
        BookingModule.MeterName.Should().Be("TicketFlashSale.Booking");

        metrics.RecordSeatHoldDuration(12.5, HoldStrategy.AtomicCas, BookingMetrics.HoldResultSuccess);
        metrics.RecordSeatHoldDuration(3.25, HoldStrategy.PessimisticLock, BookingMetrics.HoldResultConflict);

        measurements.Should().HaveCount(2);
        measurements[0].InstrumentName.Should().Be(BookingMetrics.SeatHoldDurationInstrumentName);
        measurements[0].InstrumentName.Should().Be("tfs_booking_seat_hold_duration_ms");
        measurements[0].Unit.Should().Be("ms");
        measurements[0].Value.Should().Be(12.5);
        measurements[0].Tags.Should().Contain(new KeyValuePair<string, object?>("strategy", "atomic_cas"));
        measurements[0].Tags.Should().Contain(new KeyValuePair<string, object?>("result", "success"));

        measurements[1].Tags.Should().Contain(new KeyValuePair<string, object?>("strategy", "pessimistic_lock"));
        measurements[1].Tags.Should().Contain(new KeyValuePair<string, object?>("result", "conflict"));
    }

    [Fact]
    public void RecordOrderHoldConflict_ShouldEmitCounterWithExpectedNameUnitAndTags()
    {
        using TestMeterFactory factory = new();
        using BookingMetrics metrics = new(factory);

        List<(string InstrumentName, string? Unit, long Value, Dictionary<string, object?> Tags)> measurements = [];
        using MeterListener listener = new();
        listener.InstrumentPublished = (instrument, meterListener) =>
        {
            if (ReferenceEquals(instrument.Meter, factory.CreatedMeter))
            {
                meterListener.EnableMeasurementEvents(instrument);
            }
        };
        listener.SetMeasurementEventCallback<long>((instrument, measurement, tags, _) =>
        {
            measurements.Add((
                instrument.Name,
                instrument.Unit,
                measurement,
                tags.ToArray().ToDictionary(kv => kv.Key, kv => kv.Value)));
        });
        listener.Start();

        metrics.RecordOrderHoldConflict(HoldStrategy.AtomicCas, BookingMetrics.ConflictReasonFastFail);
        metrics.RecordOrderHoldConflict(HoldStrategy.PessimisticLock, BookingMetrics.ConflictReasonLockOrCas);

        measurements.Should().HaveCount(2);
        measurements[0].InstrumentName.Should().Be(BookingMetrics.OrderHoldConflictInstrumentName);
        measurements[0].InstrumentName.Should().Be("tfs_booking_order_hold_conflict_total");
        measurements[0].Unit.Should().Be("{conflict}");
        measurements[0].Value.Should().Be(1);
        measurements[0].Tags.Should().Contain(new KeyValuePair<string, object?>("strategy", "atomic_cas"));
        measurements[0].Tags.Should().Contain(new KeyValuePair<string, object?>("reason", "fast_fail"));

        measurements[1].Tags.Should().Contain(new KeyValuePair<string, object?>("strategy", "pessimistic_lock"));
        measurements[1].Tags.Should().Contain(new KeyValuePair<string, object?>("reason", "lock_or_cas"));
    }

    private sealed class TestMeterFactory : IMeterFactory
    {
        public Meter? CreatedMeter { get; private set; }

        public Meter Create(MeterOptions options)
        {
            CreatedMeter = new Meter(options);
            return CreatedMeter;
        }

        public void Dispose() => CreatedMeter?.Dispose();
    }
}
