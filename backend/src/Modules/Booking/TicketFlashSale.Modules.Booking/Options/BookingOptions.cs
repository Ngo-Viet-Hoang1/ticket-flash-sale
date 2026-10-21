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
    public int HoldDurationMinutes { get; set; } = 5;
    public int MaxSeatsPerUserPerEvent { get; set; } = 4;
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

        return failures.Count > 0
            ? ValidateOptionsResult.Fail(failures)
            : ValidateOptionsResult.Success;
    }
}
