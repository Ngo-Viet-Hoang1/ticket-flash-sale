using Microsoft.AspNetCore.Builder;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using TicketFlashSale.Modules.Events.Data;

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

        services.AddDbContext<EventsDbContext>(options =>
            options
                .UseNpgsql(
                    connectionString,
                    npgsql => npgsql.MigrationsHistoryTable(
                        HistoryRepository.DefaultTableName,
                        EventsDbContext.Schema))
                .UseSnakeCaseNamingConvention());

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
