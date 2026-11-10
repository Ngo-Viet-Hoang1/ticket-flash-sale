using Microsoft.Extensions.Options;

namespace TicketFlashSale.Modules.Booking.Options;

internal enum HoldStrategy
{
    AtomicCas = 0,
    PessimisticLock = 1
}

internal sealed class BookingOptions
{
    public const string SectionName = "Booking";

    public HoldStrategy HoldStrategy { get; set; } = HoldStrategy.AtomicCas;
    public bool EnableDeterministicLockOrdering { get; set; } = true;
    public bool EnablePreTransactionFastFail { get; set; } = true;
    public int HoldDurationMinutes { get; set; } = 5;
    public int MaxSeatsPerUserPerEvent { get; set; } = 4;
    public string TicketSigningKey { get; set; } = string.Empty;
    public ExpirationScannerOptions ExpirationScanner { get; set; } = new();
}

internal sealed class ExpirationScannerOptions
{
    public bool Enabled { get; set; } = true;
    public int IntervalSeconds { get; set; } = 10;
    public int BatchSize { get; set; } = 100;
    public int AdaptiveDrainDelayMs { get; set; } = 250;
    public int MaxConsecutiveBatches { get; set; } = 10;
}

internal sealed class BookingOptionsValidator : IValidateOptions<BookingOptions>
{
    public ValidateOptionsResult Validate(string? name, BookingOptions options)
    {
        List<string> failures = [];

        if (!Enum.IsDefined(options.HoldStrategy))
        {
            failures.Add($"Invalid Booking:HoldStrategy value '{options.HoldStrategy}'.");
        }

        if (options.HoldDurationMinutes <= 0)
        {
            failures.Add("Booking:HoldDurationMinutes must be greater than 0.");
        }

        if (options.MaxSeatsPerUserPerEvent <= 0)
        {
            failures.Add("Booking:MaxSeatsPerUserPerEvent must be greater than 0.");
        }

        if (string.IsNullOrWhiteSpace(options.TicketSigningKey) || options.TicketSigningKey.Length < 32)
        {
            failures.Add("Booking:TicketSigningKey must be at least 32 characters long.");
        }

        ExpirationScannerOptions scanner = options.ExpirationScanner;
        if (scanner.IntervalSeconds <= 0)
        {
            failures.Add("Booking:ExpirationScanner:IntervalSeconds must be greater than 0.");
        }

        if (scanner.BatchSize is < 1 or > 1000)
        {
            failures.Add("Booking:ExpirationScanner:BatchSize must be between 1 and 1000.");
        }

        if (scanner.AdaptiveDrainDelayMs < 0)
        {
            failures.Add("Booking:ExpirationScanner:AdaptiveDrainDelayMs must be greater than or equal to 0.");
        }

        if (scanner.MaxConsecutiveBatches is < 1 or > 100)
        {
            failures.Add("Booking:ExpirationScanner:MaxConsecutiveBatches must be between 1 and 100.");
        }

        return failures.Count > 0
            ? ValidateOptionsResult.Fail(failures)
            : ValidateOptionsResult.Success;
    }
}
