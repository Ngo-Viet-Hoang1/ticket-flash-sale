using Microsoft.Extensions.Options;
using TicketFlashSale.Modules.Payments.Options;

namespace TicketFlashSale.UnitTests.Payments;

public class PaymentsOptionsAndValidatorsTests
{
    [Fact]
    public void PaymentsOptionsValidator_EmptyProviderOrInvalidMockSimulation_ShouldFail()
    {
        PaymentsOptionsValidator validator = new();

        ValidateOptionsResult emptyProvider = validator.Validate(null, new PaymentsOptions
        {
            Provider = " ",
            EnableMockSimulation = false
        });
        emptyProvider.Failed.Should().BeTrue();

        ValidateOptionsResult badSimProvider = validator.Validate(null, new PaymentsOptions
        {
            Provider = "PayPalSandbox",
            EnableMockSimulation = true
        });
        badSimProvider.Failed.Should().BeTrue();

        ValidateOptionsResult valid = validator.Validate(null, new PaymentsOptions
        {
            Provider = "MockPay",
            EnableMockSimulation = true
        });
        valid.Succeeded.Should().BeTrue();
    }
}
