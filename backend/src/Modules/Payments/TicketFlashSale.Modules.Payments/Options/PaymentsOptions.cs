using Microsoft.Extensions.Options;

namespace TicketFlashSale.Modules.Payments.Options;

public sealed class PaymentsOptions
{
    public const string SectionName = "Payments";
    public const string MockPayProvider = "MockPay";

    public string Provider { get; set; } = MockPayProvider;
    public bool EnableMockSimulation { get; set; }
}

public sealed class PaymentsOptionsValidator : IValidateOptions<PaymentsOptions>
{
    public ValidateOptionsResult Validate(string? name, PaymentsOptions options)
    {
        List<string> failures = [];

        if (string.IsNullOrWhiteSpace(options.Provider))
        {
            failures.Add("Payments:Provider is required.");
        }

        if (options.EnableMockSimulation && options.Provider != PaymentsOptions.MockPayProvider)
        {
            failures.Add("Payments:EnableMockSimulation can only be true when Payments:Provider is 'MockPay'.");
        }

        return failures.Count > 0
            ? ValidateOptionsResult.Fail(failures)
            : ValidateOptionsResult.Success;
    }
}
