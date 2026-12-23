using Microsoft.Extensions.Options;
using TicketFlashSale.Modules.Events.Contracts;

namespace TicketFlashSale.Modules.Events.Options;

internal sealed class SeedingOptions
{
    public const string SectionName = "Seeding";

    public SeedProfile Profile { get; set; } = SeedProfile.Dev;
}

internal sealed class SeedingOptionsValidator : IValidateOptions<SeedingOptions>
{
    public ValidateOptionsResult Validate(string? name, SeedingOptions options)
    {
        if (!Enum.IsDefined(options.Profile))
        {
            return ValidateOptionsResult.Fail($"Invalid Seeding:Profile value '{options.Profile}'.");
        }

        return ValidateOptionsResult.Success;
    }
}
