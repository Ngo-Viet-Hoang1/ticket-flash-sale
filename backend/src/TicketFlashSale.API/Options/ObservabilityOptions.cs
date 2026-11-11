using Microsoft.Extensions.Options;

namespace TicketFlashSale.API.Options;

internal sealed class ObservabilityOptions
{
    public const string SectionName = "Observability";

    public string ServiceName { get; set; } = "TicketFlashSale.API";

    public PrometheusObservabilityOptions Prometheus { get; set; } = new();
}

internal sealed class PrometheusObservabilityOptions
{
    public bool Enabled { get; set; } = true;

    public string ScrapeEndpointPath { get; set; } = "/metrics";
}

internal sealed class ObservabilityOptionsValidator : IValidateOptions<ObservabilityOptions>
{
    public ValidateOptionsResult Validate(string? name, ObservabilityOptions options)
    {
        List<string> failures = [];

        if (string.IsNullOrWhiteSpace(options.ServiceName))
        {
            failures.Add("Observability:ServiceName must not be empty.");
        }

        if (options.Prometheus.Enabled)
        {
            if (string.IsNullOrWhiteSpace(options.Prometheus.ScrapeEndpointPath)
                || !options.Prometheus.ScrapeEndpointPath.StartsWith('/'))
            {
                failures.Add("Observability:Prometheus:ScrapeEndpointPath must start with '/' when Prometheus is enabled.");
            }
        }

        return failures.Count > 0
            ? ValidateOptionsResult.Fail(failures)
            : ValidateOptionsResult.Success;
    }
}
