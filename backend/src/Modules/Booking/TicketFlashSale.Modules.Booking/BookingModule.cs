using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using TicketFlashSale.Modules.Booking.Contracts;
using TicketFlashSale.Modules.Booking.Data;
using TicketFlashSale.Modules.Booking.Features.CreateOrder;
using TicketFlashSale.Modules.Booking.Options;
using TicketFlashSale.Modules.Booking.Services;
using TicketFlashSale.Shared.Persistence.Interceptors;

namespace TicketFlashSale.Modules.Booking;

public static class BookingModule
{
    public const string MeterName = "TicketFlashSale.Booking";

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

        services.AddSingleton<IValidateOptions<BookingOptions>, BookingOptionsValidator>();
        services
            .AddOptions<BookingOptions>()
            .Bind(configuration.GetSection(BookingOptions.SectionName))
            .ValidateOnStart();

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

        services.AddScoped<AtomicCasSeatHoldStrategy>();
        services.AddScoped<PessimisticLockSeatHoldStrategy>();
        services.AddScoped<ISeatHoldStrategy>(sp =>
        {
            BookingOptions bookingOptions = sp.GetRequiredService<IOptions<BookingOptions>>().Value;
            return bookingOptions.HoldStrategy switch
            {
                HoldStrategy.AtomicCas => sp.GetRequiredService<AtomicCasSeatHoldStrategy>(),
                HoldStrategy.PessimisticLock => sp.GetRequiredService<PessimisticLockSeatHoldStrategy>(),
                _ => throw new InvalidOperationException($"Unsupported hold strategy '{bookingOptions.HoldStrategy}'.")
            };
        });

        services.AddMetrics();
        services.AddSingleton<BookingMetrics>();
        services.AddSingleton<TicketQrSigner>();
        services.AddSingleton<OrderExpirationScanner>();
        services.AddHostedService(sp => sp.GetRequiredService<OrderExpirationScanner>());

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
        IReadOnlyList<BookingEventSeedInputDto> seedInputs,
        CancellationToken ct = default)
    {
        await using AsyncServiceScope scope = services.CreateAsyncScope();
        BookingDataSeeder seeder = scope.ServiceProvider.GetRequiredService<BookingDataSeeder>();
        await seeder.SeedEventsInventoryAsync(seedInputs, ct);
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

    public static async Task<int> ResetAllBookingInventoriesAsync(
        this IServiceProvider services,
        CancellationToken ct = default)
    {
        await using AsyncServiceScope scope = services.CreateAsyncScope();
        BookingDataSeeder seeder = scope.ServiceProvider.GetRequiredService<BookingDataSeeder>();
        return await seeder.ResetAllOnSaleInventoriesAsync(ct);
    }

    public static async Task ReSeedBookingInventoryAsync(
        this IServiceProvider services,
        IReadOnlyList<BookingEventSeedInputDto> seedInputs,
        CancellationToken ct = default)
    {
        await using AsyncServiceScope scope = services.CreateAsyncScope();
        BookingDataSeeder seeder = scope.ServiceProvider.GetRequiredService<BookingDataSeeder>();
        await seeder.ReSeedAsync(seedInputs, ct);
    }
}
