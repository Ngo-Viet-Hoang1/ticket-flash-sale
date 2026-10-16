using FluentValidation;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using TicketFlashSale.Modules.Events.Data;
using TicketFlashSale.Modules.Events.Services;
using TicketFlashSale.Shared.Persistence.Interceptors;

namespace TicketFlashSale.Modules.Events;

public static class EventsModule
{
    public static IServiceCollection AddEventsModule(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        string? connectionString = configuration.GetConnectionString("Database");
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException(
                "Connection string 'ConnectionStrings:Database' is missing. Configure PostgreSQL connection settings.");
        }

        services.TryAddSingleton<AuditableEntityInterceptor>();

        services.AddDbContextPool<EventsDbContext>((sp, options) =>
        {
            options
                .UseNpgsql(
                    connectionString,
                    npgsql => npgsql.MigrationsHistoryTable(
                        HistoryRepository.DefaultTableName,
                        EventsDbContext.Schema))
                .UseSnakeCaseNamingConvention()
                .AddInterceptors(sp.GetRequiredService<AuditableEntityInterceptor>());
        });

        services.AddScoped<EventsDataSeeder>();
        services.AddHostedService<EventLifecycleSyncWorker>();
        services.AddValidatorsFromAssembly(typeof(EventsModule).Assembly, includeInternalTypes: true);

        return services;
    }

    public static async Task UseEventsDevelopmentSetupAsync(
        this WebApplication app,
        CancellationToken ct = default)
    {
        if (!app.Environment.IsDevelopment() || EF.IsDesignTime)
        {
            return;
        }

        await using AsyncServiceScope scope = app.Services.CreateAsyncScope();
        EventsDbContext db = scope.ServiceProvider.GetRequiredService<EventsDbContext>();
        await db.Database.MigrateAsync(ct);

        EventsDataSeeder seeder = scope.ServiceProvider.GetRequiredService<EventsDataSeeder>();
        await seeder.SeedAsync(ct);

        app.MapPost("/api/test/events/reset-flagship-inventory", async (EventsDataSeeder dataSeeder, CancellationToken token) =>
        {
            await dataSeeder.ResetFlagshipInventoryAsync(token);
            return Results.Ok(new { message = "Flagship event inventory reset to Available successfully." });
        })
        .WithName("ResetFlagshipInventory")
        .WithTags("Testing");

        app.MapPost("/api/test/events/reseed", async (EventsDataSeeder dataSeeder, CancellationToken token) =>
        {
            await dataSeeder.ReSeedAsync(token);
            return Results.Ok(new { message = "Events module database re-seeded successfully with USD prices and normalized showtimes." });
        })
        .WithName("ReSeedEventsDatabase")
        .WithTags("Testing");
    }

    public static async Task MigrateEventsSchemaAsync(
        this IServiceProvider services,
        CancellationToken ct = default)
    {
        await using AsyncServiceScope scope = services.CreateAsyncScope();
        EventsDbContext db = scope.ServiceProvider.GetRequiredService<EventsDbContext>();
        await db.Database.MigrateAsync(ct);
    }
}
