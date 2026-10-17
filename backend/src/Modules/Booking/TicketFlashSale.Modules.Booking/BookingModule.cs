using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using TicketFlashSale.Modules.Booking.Contracts;
using TicketFlashSale.Modules.Booking.Data;
using TicketFlashSale.Shared.Persistence.Interceptors;

namespace TicketFlashSale.Modules.Booking;

public static class BookingModule
{
    public static IServiceCollection AddBookingModule(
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

        services.AddDbContextPool<BookingDbContext>((sp, options) =>
        {
            options
                .UseNpgsql(
                    connectionString,
                    npgsql => npgsql.MigrationsHistoryTable(
                        HistoryRepository.DefaultTableName,
                        BookingDbContext.Schema))
                .UseSnakeCaseNamingConvention()
                .AddInterceptors(sp.GetRequiredService<AuditableEntityInterceptor>());
        });

        services.AddScoped<BookingDataSeeder>();
        services.AddValidatorsFromAssembly(typeof(BookingModule).Assembly, includeInternalTypes: true);

        return services;
    }

    public static async Task MigrateBookingSchemaAsync(
        this IServiceProvider services,
        CancellationToken ct = default)
    {
        await using AsyncServiceScope scope = services.CreateAsyncScope();
        BookingDbContext db = scope.ServiceProvider.GetRequiredService<BookingDbContext>();
        await db.Database.MigrateAsync(ct);
    }

    public static async Task SeedBookingInventoryAsync(
        this IServiceProvider services,
        BookingEventSeedInputDto seedInput,
        CancellationToken ct = default)
    {
        await using AsyncServiceScope scope = services.CreateAsyncScope();
        BookingDataSeeder seeder = scope.ServiceProvider.GetRequiredService<BookingDataSeeder>();
        await seeder.SeedEventInventoryAsync(seedInput, ct);
    }

    public static async Task ResetBookingInventoryAsync(
        this IServiceProvider services,
        Guid eventId,
        CancellationToken ct = default)
    {
        await using AsyncServiceScope scope = services.CreateAsyncScope();
        BookingDataSeeder seeder = scope.ServiceProvider.GetRequiredService<BookingDataSeeder>();
        await seeder.ResetEventInventoryAsync(eventId, ct);
    }

    public static async Task ReSeedBookingInventoryAsync(
        this IServiceProvider services,
        BookingEventSeedInputDto seedInput,
        CancellationToken ct = default)
    {
        await using AsyncServiceScope scope = services.CreateAsyncScope();
        BookingDataSeeder seeder = scope.ServiceProvider.GetRequiredService<BookingDataSeeder>();
        await seeder.ReSeedAsync(seedInput, ct);
    }
}
