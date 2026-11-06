using System.Net;
using Microsoft.AspNetCore.HttpOverrides;
using TicketFlashSale.API.Services;
using TicketFlashSale.Shared.Contracts;
using TicketFlashSale.Shared.Persistence.Interceptors;

namespace TicketFlashSale.API.Extensions;

public static class InfrastructureExtensions
{
    public static IServiceCollection AddApiInfrastructure(
        this IServiceCollection services,
        IWebHostEnvironment environment,
        IConfiguration configuration)
    {
        if (!environment.IsDevelopment()
            && !environment.IsEnvironment("IntegrationTesting")
            && configuration.GetValue<bool>("Payments:EnableMockSimulation"))
        {
            throw new InvalidOperationException(
                "Payments:EnableMockSimulation cannot be enabled outside Development.");
        }

        services.Configure<HostOptions>(options =>
        {
            options.ShutdownTimeout = TimeSpan.FromSeconds(environment.IsDevelopment() ? 2 : 30);
        });

        if (!environment.IsDevelopment())
        {
            services.Configure<ForwardedHeadersOptions>(options =>
            {
                options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
                options.ForwardLimit = 1;

                string[]? knownProxies = configuration.GetSection("ReverseProxy:KnownProxies").Get<string[]>();
                if (knownProxies is not null)
                {
                    foreach (string proxy in knownProxies)
                    {
                        if (IPAddress.TryParse(proxy, out IPAddress? ipAddress))
                        {
                            options.KnownProxies.Add(ipAddress);
                        }
                    }
                }
            });
        }

        services.AddHttpContextAccessor();
        services.AddScoped<IExecutionContextAccessor, ExecutionContextAccessor>();
        services.AddScoped<AuthCookieService>();
        services.AddScoped<EventCompositionService>();
        services.AddScoped<OrderCompositionService>();
        services.AddScoped<TicketCompositionService>();
        services.AddScoped<PaymentOrchestrator>();
        services.AddSingleton(TimeProvider.System);
        services.AddSingleton<AuditableEntityInterceptor>();

        return services;
    }
}
