using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using TicketFlashSale.Modules.Events.Contracts;
using TicketFlashSale.Modules.Events.Data;
using TicketFlashSale.Modules.Events.Options;
using TicketFlashSale.Modules.Events.Services;
using TicketFlashSale.Shared.Persistence.Interceptors;

namespace TicketFlashSale.Modules.Events;

public static class EventsModule
{
    public static Guid FlagshipEventId => EventsDataSeeder.FlagshipEventId;
    public static Guid SupernovaConcertEventId => EventsDataSeeder.SupernovaConcertEventId;
    public static Guid EsportsFinalsEventId => EventsDataSeeder.EsportsFinalsEventId;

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

        services.TryAddSingleton(TimeProvider.System);
        services.TryAddSingleton<AuditableEntityInterceptor>();

        services.AddSingleton<IValidateOptions<SeedingOptions>, SeedingOptionsValidator>();
        services
            .AddOptions<SeedingOptions>()
            .Bind(configuration.GetSection(SeedingOptions.SectionName))
            .ValidateOnStart();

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

    public static async Task SeedEventsAsync(
        this IServiceProvider services,
        CancellationToken ct = default)
    {
        await using AsyncServiceScope scope = services.CreateAsyncScope();
        EventsDataSeeder seeder = scope.ServiceProvider.GetRequiredService<EventsDataSeeder>();
        await seeder.SeedAsync(ct);
    }

    public static async Task MigrateEventsSchemaAsync(
        this IServiceProvider services,
        CancellationToken ct = default)
    {
        await using AsyncServiceScope scope = services.CreateAsyncScope();
        EventsDbContext db = scope.ServiceProvider.GetRequiredService<EventsDbContext>();
        await db.Database.MigrateAsync(ct);
    }

    public static async Task<IReadOnlyList<EventSeedBlueprintDto>> GetSeedBlueprintsAsync(
        this IServiceProvider services,
        CancellationToken ct = default)
    {
        await using AsyncServiceScope scope = services.CreateAsyncScope();
        EventsDataSeeder seeder = scope.ServiceProvider.GetRequiredService<EventsDataSeeder>();
        return await seeder.GetSeedBlueprintsAsync(ct);
    }

    public static async Task ReSeedEventsAsync(
        this IServiceProvider services,
        CancellationToken ct = default)
    {
        await using AsyncServiceScope scope = services.CreateAsyncScope();
        EventsDataSeeder seeder = scope.ServiceProvider.GetRequiredService<EventsDataSeeder>();
        await seeder.ReSeedAsync(ct);
    }
}
