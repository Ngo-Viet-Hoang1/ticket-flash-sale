using Microsoft.Extensions.Options;
using TicketFlashSale.API.Options;

namespace TicketFlashSale.UnitTests.API;

public sealed class ObservabilityOptionsValidatorTests
{
    private readonly ObservabilityOptionsValidator _validator = new();

    [Fact]
    public void Validate_DefaultOptions_ShouldSucceed()
    {
        ObservabilityOptions options = new();

        ValidateOptionsResult result = _validator.Validate(null, options);

        result.Succeeded.Should().BeTrue();
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Validate_EmptyOrWhitespaceServiceName_ShouldFail(string serviceName)
    {
        ObservabilityOptions options = new()
        {
            ServiceName = serviceName
        };

        ValidateOptionsResult result = _validator.Validate(null, options);

        result.Failed.Should().BeTrue();
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("metrics")]
    public void Validate_InvalidScrapeEndpointPathWhenPrometheusEnabled_ShouldFail(string path)
    {
        ObservabilityOptions options = new()
        {
            Prometheus = new PrometheusObservabilityOptions
            {
                Enabled = true,
                ScrapeEndpointPath = path
            }
        };

        ValidateOptionsResult result = _validator.Validate(null, options);

        result.Failed.Should().BeTrue();
    }

    [Theory]
    [InlineData("")]
    [InlineData("metrics")]
    public void Validate_InvalidScrapeEndpointPathWhenPrometheusDisabled_ShouldSucceed(string path)
    {
        ObservabilityOptions options = new()
        {
            Prometheus = new PrometheusObservabilityOptions
            {
                Enabled = false,
                ScrapeEndpointPath = path
            }
        };

        ValidateOptionsResult result = _validator.Validate(null, options);

        result.Succeeded.Should().BeTrue();
    }
}
