using System.Collections.Concurrent;
using System.Data.Common;
using System.Globalization;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Npgsql;
using Testcontainers.PostgreSql;
using TicketFlashSale.API.Extensions;
using TicketFlashSale.IntegrationTests.Identity;
using TicketFlashSale.Modules.Booking;
using TicketFlashSale.Modules.Booking.Contracts;
using TicketFlashSale.Modules.Booking.Data;
using TicketFlashSale.Modules.Events;
using TicketFlashSale.Modules.Events.Contracts;
using TicketFlashSale.Modules.Events.Data;
using TicketFlashSale.Modules.Identity;
using TicketFlashSale.Modules.Identity.Data.Entities;
using TicketFlashSale.Modules.Identity.Services;
using TicketFlashSale.Modules.Payments;
using TicketFlashSale.Modules.Payments.Contracts;
using TicketFlashSale.Modules.Payments.Data;
using TicketFlashSale.Modules.Payments.Services;
using TicketFlashSale.Shared.Persistence.Interceptors;

namespace TicketFlashSale.IntegrationTests.Booking;

[CollectionDefinition(Name)]
public sealed class BookingOrdersCollectionDefinition : ICollectionFixture<BookingOrdersFixture>
{
    public const string Name = "BookingOrders";
}

public sealed class BookingOrdersFixture : IAsyncLifetime
{
    private const string _templateDbName = "booking_template";

    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:17-alpine")
        .WithCommand(
            "-c", "fsync=off",
            "-c", "synchronous_commit=off",
            "-c", "full_page_writes=off",
            "-c", "max_connections=300")
        .Build();

    public AtomicCasOrdersWebAppFactory AtomicCas { get; private set; } = default!;
    public PessimisticLockOrdersWebAppFactory PessimisticLock { get; private set; } = default!;
    public UnorderedPessimisticLockOrdersWebAppFactory UnorderedPessimisticLock { get; private set; } = default!;
    public InterceptedAtomicCasOrdersWebAppFactory InterceptedAtomicCas { get; private set; } = default!;

    public async Task InitializeAsync()
    {
        await _postgres.StartAsync();

        string adminConnectionString = _postgres.GetConnectionString();
        string templateConnectionString = BuildDatabaseConnectionString(adminConnectionString, _templateDbName);

        await CreateDatabaseAsync(adminConnectionString, _templateDbName);
        await SeedTemplateDatabaseAsync(templateConnectionString);

        NpgsqlConnection.ClearAllPools();
        await TerminateConnectionsAsync(adminConnectionString, _templateDbName);

        await CloneDatabaseFromTemplateAsync(adminConnectionString, "orders_cas");
        await CloneDatabaseFromTemplateAsync(adminConnectionString, "orders_pessimistic");
        await CloneDatabaseFromTemplateAsync(adminConnectionString, "orders_unordered");
        await CloneDatabaseFromTemplateAsync(adminConnectionString, "orders_intercepted");

        AtomicCas = new AtomicCasOrdersWebAppFactory(BuildDatabaseConnectionString(adminConnectionString, "orders_cas"));
        PessimisticLock = new PessimisticLockOrdersWebAppFactory(BuildDatabaseConnectionString(adminConnectionString, "orders_pessimistic"));
        UnorderedPessimisticLock = new UnorderedPessimisticLockOrdersWebAppFactory(BuildDatabaseConnectionString(adminConnectionString, "orders_unordered"));
        InterceptedAtomicCas = new InterceptedAtomicCasOrdersWebAppFactory(BuildDatabaseConnectionString(adminConnectionString, "orders_intercepted"));
    }

    public async Task DisposeAsync()
    {
        await DisposeFactoryAsync(AtomicCas);
        await DisposeFactoryAsync(PessimisticLock);
        await DisposeFactoryAsync(UnorderedPessimisticLock);
        await DisposeFactoryAsync(InterceptedAtomicCas);
        NpgsqlConnection.ClearAllPools();
        await _postgres.DisposeAsync();
    }

    private static string BuildDatabaseConnectionString(string baseConnectionString, string databaseName)
    {
        NpgsqlConnectionStringBuilder builder = new(baseConnectionString)
        {
            Database = databaseName
        };
        return builder.ConnectionString;
    }

    private static async Task CreateDatabaseAsync(string adminConnectionString, string databaseName)
    {
        await using NpgsqlConnection conn = new(adminConnectionString);
        await conn.OpenAsync();
        await using NpgsqlCommand cmd = new($@"CREATE DATABASE ""{databaseName}"";", conn);
        await cmd.ExecuteNonQueryAsync();
    }

    private static async Task SeedTemplateDatabaseAsync(string templateConnectionString)
    {
        await using TemplateSeedWebAppFactory templateFactory = new(templateConnectionString);
        IServiceProvider services = templateFactory.Services;

        await services.MigrateIdentitySchemaAsync();
        await services.MigrateEventsSchemaAsync();
        await services.MigrateBookingSchemaAsync();
        await services.MigratePaymentsSchemaAsync();
        await services.SeedEventsAsync();

        EventSeedBlueprintDto? blueprint = await services.GetFlagshipSeedBlueprintAsync();
        blueprint.Should().NotBeNull();
        await services.SeedBookingInventoryAsync(DevelopmentSetupExtensions.ToBookingSeedInput(blueprint!));
    }

    private static async Task TerminateConnectionsAsync(string adminConnectionString, string databaseName)
    {
        await using NpgsqlConnection conn = new(adminConnectionString);
        await conn.OpenAsync();
        await using NpgsqlCommand cmd = new(
            """
            SELECT pg_terminate_backend(pid)
            FROM pg_stat_activity
            WHERE datname = @dbName AND pid <> pg_backend_pid();
            """,
            conn);
        cmd.Parameters.AddWithValue("dbName", databaseName);
        await cmd.ExecuteNonQueryAsync();
    }

    private static async Task CloneDatabaseFromTemplateAsync(string adminConnectionString, string targetDatabase)
    {
        await using NpgsqlConnection conn = new(adminConnectionString);
        await conn.OpenAsync();
        await using NpgsqlCommand cmd = new(
            $@"CREATE DATABASE ""{targetDatabase}"" TEMPLATE ""{_templateDbName}"";",
            conn);
        await cmd.ExecuteNonQueryAsync();
    }

    private static async Task DisposeFactoryAsync(OrdersWebAppFactory? factory)
    {
        if (factory is not null)
        {
            await factory.DisposeAsync();
        }
    }

    private sealed class TemplateSeedWebAppFactory(string databaseConnectionString)
        : OrdersWebAppFactory(databaseConnectionString)
    {
        protected override string HoldStrategy => "AtomicCas";
    }
}

public abstract class OrdersWebAppFactory(string databaseConnectionString) : WebApplicationFactory<Program>
{
    public const string TestTicketSigningKey = "integration-test-ticket-qr-signing-key-at-least-32-bytes!";
    public const string TestWebhookSecret = "integration-test-payments-webhook-secret-at-least-32-bytes!";

    private readonly MutableTimeProvider _timeProvider = new();

    public static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    protected abstract string HoldStrategy { get; }

    protected virtual bool EnableDeterministicLockOrdering => true;

    protected virtual int HoldDurationMinutes => 5;

    protected virtual int MaxSeatsPerUserPerEvent => 4;

    internal MutableTimeProvider Clock => _timeProvider;

    public string ConnectionString
    {
        get
        {
            NpgsqlConnectionStringBuilder builder = new(databaseConnectionString)
            {
                MaxPoolSize = 80,
                Timeout = 60
            };
            return builder.ConnectionString;
        }
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("IntegrationTesting");
        builder.UseSetting("ConnectionStrings:Database", ConnectionString);
        builder.UseSetting("Jwt:SecretKey", "integration-test-super-secret-signing-key-at-least-32-bytes!");
        builder.UseSetting("Jwt:Issuer", "TicketFlashSale.IntegrationTests");
        builder.UseSetting("Jwt:Audience", "TicketFlashSale.IntegrationTests.Client");
        builder.UseSetting("Jwt:AccessTokenExpirationMinutes", "15");
        builder.UseSetting("Jwt:RefreshTokenExpirationDays", "7");
        builder.UseSetting("Cors:AllowedOrigins:0", "http://localhost:3000");
        builder.UseSetting("RateLimiting:AuthPermitLimit", "5000");
        builder.UseSetting("RateLimiting:PublicReadPermitLimit", "5000");
        builder.UseSetting("Booking:HoldStrategy", HoldStrategy);
        builder.UseSetting("Booking:EnableDeterministicLockOrdering", EnableDeterministicLockOrdering ? "true" : "false");
        builder.UseSetting("Booking:HoldDurationMinutes", HoldDurationMinutes.ToString(CultureInfo.InvariantCulture));
        builder.UseSetting("Booking:MaxSeatsPerUserPerEvent", MaxSeatsPerUserPerEvent.ToString(CultureInfo.InvariantCulture));
        builder.UseSetting("Booking:TicketSigningKey", TestTicketSigningKey);
        builder.UseSetting("Booking:ExpirationScanner:Enabled", "false");
        builder.UseSetting("Payments:Provider", "MockPay");
        builder.UseSetting("Payments:WebhookSecret", TestWebhookSecret);
        builder.UseSetting("Payments:EnableMockSimulation", "true");

        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<TimeProvider>();
            services.AddSingleton<TimeProvider>(_timeProvider);
            ConfigureAdditionalTestServices(services);
        });
    }

    protected virtual void ConfigureAdditionalTestServices(IServiceCollection services)
    {
    }

    public string CreateBearerToken(Guid userId, string role = "USER")
    {
        using IServiceScope scope = Services.CreateScope();
        ITokenService tokenService = scope.ServiceProvider.GetRequiredService<ITokenService>();
        ApplicationUser user = new()
        {
            Id = userId,
            Email = $"orders-{userId:N}@tfs.vn",
            FullName = "Orders Integration Test User"
        };

        (string accessToken, _) = tokenService.GenerateAccessToken(user, role);
        return accessToken;
    }

    public HttpClient CreateAuthorizedClient(Guid userId, string role = "USER")
    {
        HttpClient client = CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost"),
            HandleCookies = false
        });
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", CreateBearerToken(userId, role));
        return client;
    }

    public async Task ResetFlagshipInventoryAsync() =>
        await Services.ResetBookingInventoryAsync(EventsDataSeeder.FlagshipEventId);

    public async Task ResetPaymentsDataAsync()
    {
        await using AsyncServiceScope scope = Services.CreateAsyncScope();
        PaymentsDbContext db = scope.ServiceProvider.GetRequiredService<PaymentsDbContext>();
        await db.Refunds.ExecuteDeleteAsync();
        await db.WebhookEvents.ExecuteDeleteAsync();
        await db.PaymentTransactions.ExecuteDeleteAsync();
    }

    public static HttpRequestMessage CreateSignedWebhookRequest(
        PaymentWebhookRequest payload,
        string? signatureOverride = null,
        bool includeSignatureHeader = true)
    {
        byte[] rawBody = JsonSerializer.SerializeToUtf8Bytes(payload, JsonOptions);
        return CreateRawWebhookRequest(rawBody, signatureOverride, includeSignatureHeader);
    }

    public static HttpRequestMessage CreateRawWebhookRequest(
        byte[] rawBody,
        string? signatureOverride = null,
        bool includeSignatureHeader = true)
    {
        HttpRequestMessage request = new(HttpMethod.Post, "/api/v1/payments/webhook")
        {
            Content = new ByteArrayContent(rawBody)
        };
        request.Content.Headers.ContentType = new MediaTypeHeaderValue("application/json", Encoding.UTF8.WebName);

        if (includeSignatureHeader)
        {
            string signature = signatureOverride ?? HmacWebhookSignatureVerifier.ComputeSignatureHeader(TestWebhookSecret, rawBody);
            request.Headers.Add("X-Webhook-Signature", signature);
        }

        return request;
    }

    public async Task<IReadOnlyList<Guid>> GetAvailableSeatIdsAsync(int count, int skip = 0)
    {
        await using AsyncServiceScope scope = Services.CreateAsyncScope();
        BookingDbContext db = scope.ServiceProvider.GetRequiredService<BookingDbContext>();

        return await db.EventSeats
            .AsNoTracking()
            .Where(es => es.EventId == EventsDataSeeder.FlagshipEventId && es.Status == EventSeatStatus.Available)
            .OrderBy(es => es.Id)
            .Skip(skip)
            .Take(count)
            .Select(es => es.Id)
            .ToListAsync();
    }

    public async Task<IReadOnlyList<Guid>> GetAvailableSeatsAcrossDifferentSectionsAsync(int sectionCount)
    {
        await using AsyncServiceScope scope = Services.CreateAsyncScope();
        BookingDbContext db = scope.ServiceProvider.GetRequiredService<BookingDbContext>();

        return await db.EventSeats
            .AsNoTracking()
            .Where(es => es.EventId == EventsDataSeeder.FlagshipEventId && es.Status == EventSeatStatus.Available)
            .GroupBy(es => es.SectionId)
            .Select(g => g.OrderBy(es => es.Id).First().Id)
            .Take(sectionCount)
            .ToListAsync();
    }

    public static async Task<ProblemDetails> ReadProblemDetailsAsync(HttpResponseMessage response)
    {
        ProblemDetails? problem = await response.Content.ReadFromJsonAsync<ProblemDetails>(JsonOptions);
        problem.Should().NotBeNull();
        return problem!;
    }

    public static async Task<string?> ReadProblemCodeAsync(HttpResponseMessage response)
    {
        ProblemDetails problem = await ReadProblemDetailsAsync(response);
        return problem.Extensions.TryGetValue("code", out object? value) ? value?.ToString() : null;
    }

    protected void ReplaceBookingDbContextWithInterceptor(IServiceCollection services, DbCommandInterceptor interceptor)
    {
        services.RemoveAll<BookingDbContext>();
        services.RemoveAll<DbContextOptions<BookingDbContext>>();
        services.AddDbContext<BookingDbContext>((sp, options) =>
        {
            options
                .UseNpgsql(
                    ConnectionString,
                    npgsql => npgsql.MigrationsHistoryTable(
                        HistoryRepository.DefaultTableName,
                        BookingDbContext.Schema))
                .UseSnakeCaseNamingConvention()
                .AddInterceptors(
                    sp.GetRequiredService<AuditableEntityInterceptor>(),
                    interceptor);
        });
    }
}

public sealed class AtomicCasOrdersWebAppFactory(string databaseConnectionString)
    : OrdersWebAppFactory(databaseConnectionString)
{
    protected override string HoldStrategy => "AtomicCas";
}

public sealed class PessimisticLockOrdersWebAppFactory(string databaseConnectionString)
    : OrdersWebAppFactory(databaseConnectionString)
{
    protected override string HoldStrategy => "PessimisticLock";
}

public sealed class UnorderedPessimisticLockOrdersWebAppFactory(string databaseConnectionString)
    : OrdersWebAppFactory(databaseConnectionString)
{
    private readonly DeadlockSyncInterceptor _interceptor = new();

    protected override string HoldStrategy => "PessimisticLock";
    protected override bool EnableDeterministicLockOrdering => false;

    internal DeadlockSyncInterceptor Interceptor => _interceptor;

    protected override void ConfigureAdditionalTestServices(IServiceCollection services) =>
        ReplaceBookingDbContextWithInterceptor(services, _interceptor);
}

public sealed class InterceptedAtomicCasOrdersWebAppFactory(string databaseConnectionString)
    : OrdersWebAppFactory(databaseConnectionString)
{
    private readonly CasMidTransactionHookInterceptor _interceptor = new();

    protected override string HoldStrategy => "AtomicCas";

    internal CasMidTransactionHookInterceptor Interceptor => _interceptor;

    protected override void ConfigureAdditionalTestServices(IServiceCollection services) =>
        ReplaceBookingDbContextWithInterceptor(services, _interceptor);
}

internal sealed class DeadlockSyncInterceptor : DbCommandInterceptor, IDisposable
{
    private readonly ConcurrentDictionary<Guid, int> _firstLockHits = new();
    private Barrier? _barrier;

    public ConcurrentBag<string> CapturedSqlStates { get; } = [];

    public void Arm(int participants = 2)
    {
        _firstLockHits.Clear();
        CapturedSqlStates.Clear();
        _barrier?.Dispose();
        _barrier = new Barrier(participants);
    }

    public void Disarm()
    {
        Barrier? barrier = Interlocked.Exchange(ref _barrier, null);
        barrier?.Dispose();
        _firstLockHits.Clear();
    }

    public void Dispose() => Disarm();

    public override ValueTask<DbDataReader> ReaderExecutedAsync(
        DbCommand command,
        CommandExecutedEventData eventData,
        DbDataReader result,
        CancellationToken cancellationToken = default)
    {
        Barrier? barrier = _barrier;
        if (barrier is not null &&
            eventData.Context is not null &&
            command.CommandText.Contains("FOR UPDATE", StringComparison.OrdinalIgnoreCase) &&
            command.CommandText.Contains("event_seats", StringComparison.OrdinalIgnoreCase))
        {
            int count = _firstLockHits.AddOrUpdate(eventData.Context.ContextId.InstanceId, 1, static (_, c) => c + 1);
            if (count == 1)
            {
                barrier.SignalAndWait(TimeSpan.FromSeconds(5), cancellationToken);
            }
        }

        return base.ReaderExecutedAsync(command, eventData, result, cancellationToken);
    }

    public override Task CommandFailedAsync(
        DbCommand command,
        CommandErrorEventData eventData,
        CancellationToken cancellationToken = default)
    {
        if (TryExtractPostgresException(eventData.Exception) is { } pgEx)
        {
            CapturedSqlStates.Add(pgEx.SqlState);
        }

        return base.CommandFailedAsync(command, eventData, cancellationToken);
    }

    private static PostgresException? TryExtractPostgresException(Exception? ex)
    {
        for (Exception? current = ex; current is not null; current = current.InnerException)
        {
            if (current is PostgresException pgEx)
            {
                return pgEx;
            }
        }

        return null;
    }
}

internal sealed class CasMidTransactionHookInterceptor : DbCommandInterceptor
{
    private Func<Task>? _afterFirstSeatUpdateAsync;
    private int _triggered;

    public void ArmAfterFirstSeatUpdate(Func<Task> callback)
    {
        Interlocked.Exchange(ref _triggered, 0);
        _afterFirstSeatUpdateAsync = callback;
    }

    public void Disarm() => _afterFirstSeatUpdateAsync = null;

    public override async ValueTask<int> NonQueryExecutedAsync(
        DbCommand command,
        CommandExecutedEventData eventData,
        int result,
        CancellationToken cancellationToken = default)
    {
        Func<Task>? callback = _afterFirstSeatUpdateAsync;
        if (callback is not null &&
            result == 1 &&
            command.CommandText.Contains("UPDATE", StringComparison.OrdinalIgnoreCase) &&
            command.CommandText.Contains("event_seats", StringComparison.OrdinalIgnoreCase) &&
            Interlocked.CompareExchange(ref _triggered, 1, 0) == 0)
        {
            await callback();
        }

        return await base.NonQueryExecutedAsync(command, eventData, result, cancellationToken);
    }
}
