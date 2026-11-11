using Microsoft.Extensions.Options;
using Npgsql;
using OpenTelemetry.Metrics;
using OpenTelemetry.Resources;
using TicketFlashSale.API.Options;
using TicketFlashSale.Modules.Booking;

namespace TicketFlashSale.API.Extensions;

public static class ObservabilityExtensions
{
    public static IServiceCollection AddApiObservability(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.AddSingleton<IValidateOptions<ObservabilityOptions>, ObservabilityOptionsValidator>();
        services
            .AddOptions<ObservabilityOptions>()
            .Bind(configuration.GetSection(ObservabilityOptions.SectionName))
            .ValidateOnStart();

        ObservabilityOptions obsOptions = new();
        configuration.GetSection(ObservabilityOptions.SectionName).Bind(obsOptions);

        services.AddOpenTelemetry()
            .ConfigureResource(resource => resource.AddService(obsOptions.ServiceName))
            .WithMetrics(metrics =>
            {
                metrics
                    .AddAspNetCoreInstrumentation()
                    .AddRuntimeInstrumentation()
                    .AddNpgsqlInstrumentation()
                    .AddMeter(BookingModule.MeterName);

                if (obsOptions.Prometheus.Enabled)
                {
                    metrics.AddPrometheusExporter();
                }
            });

        return services;
    }

    public static WebApplication MapApiObservability(this WebApplication app)
    {
        ObservabilityOptions options = app.Services.GetRequiredService<IOptions<ObservabilityOptions>>().Value;
        if (!options.Prometheus.Enabled)
        {
            return app;
        }

        app.MapPrometheusScrapingEndpoint(options.Prometheus.ScrapeEndpointPath)
            .AllowAnonymous()
            .DisableRateLimiting();

        return app;
    }
}
