using Microsoft.AspNetCore.HttpOverrides;
using TicketFlashSale.API.Services;
using TicketFlashSale.Shared.Contracts;

namespace TicketFlashSale.API.Extensions;

public static class InfrastructureExtensions
{
    public static IServiceCollection AddApiInfrastructure(
        this IServiceCollection services,
        IWebHostEnvironment environment)
    {
        services.Configure<HostOptions>(options =>
        {
            options.ShutdownTimeout = TimeSpan.FromSeconds(environment.IsDevelopment() ? 2 : 30);
        });

        if (!environment.IsDevelopment())
        {
            services.Configure<ForwardedHeadersOptions>(options =>
            {
                options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
            });
        }

        services.AddHttpContextAccessor();
        services.AddScoped<IExecutionContextAccessor, ExecutionContextAccessor>();
        services.AddScoped<AuthCookieService>();
        services.AddSingleton(TimeProvider.System);

        return services;
    }
}
