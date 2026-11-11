using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Testcontainers.PostgreSql;
using TicketFlashSale.Modules.Booking.Contracts;
using TicketFlashSale.Modules.Booking.Data;
using TicketFlashSale.Modules.Booking.Data.Entities;
using TicketFlashSale.Modules.Events.Data;
using TicketFlashSale.Modules.Identity.Data.Entities;
using TicketFlashSale.Modules.Identity.Services;

namespace TicketFlashSale.IntegrationTests.API;

public sealed class ResetInventoryBenchmarkTests : IAsyncLifetime
{
    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:17-alpine")
        .WithCommand(
            "-c", "fsync=off",
            "-c", "synchronous_commit=off",
            "-c", "full_page_writes=off",
            "-c", "max_connections=100")
        .Build();

    public async Task InitializeAsync()
    {
        await _postgres.StartAsync();
    }

    public async Task DisposeAsync()
    {
        NpgsqlConnection.ClearAllPools();
        await _postgres.DisposeAsync();
    }

    [Fact]
    public async Task BenchmarkStartupAndResetAllInventory_ShouldSeed600000SeatsAndResetOnSaleWithoutTouchingHistoricalEvents()
    {
        await using BenchmarkWebAppFactory factory = new(_postgres.GetConnectionString());
        using HttpClient anonymousClient = factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("http://localhost"),
            HandleCookies = false
        });

        // Trigger Benchmark startup seeding via an anonymous read
        HttpResponseMessage healthResponse = await anonymousClient.GetAsync("/healthz/live");
        healthResponse.StatusCode.Should().Be(HttpStatusCode.OK);

        Guid[] onSaleEventIds =
        [
            EventsDataSeeder.FlagshipEventId,
            EventsDataSeeder.SupernovaConcertEventId,
            EventsDataSeeder.EsportsFinalsEventId
        ];

        Guid[] historicalEventIds;
        int initialHistoricalSoldSeats;
        int initialHistoricalOrders;
        int initialHistoricalOrderItems;
        int initialHistoricalTickets;

        await using (AsyncServiceScope scope = factory.Services.CreateAsyncScope())
        {
            BookingDbContext bookingDb = scope.ServiceProvider.GetRequiredService<BookingDbContext>();

            (await bookingDb.EventSeats.CountAsync(es => es.EventId == EventsDataSeeder.FlagshipEventId)).Should().Be(40_000);
            (await bookingDb.EventSeats.CountAsync(es => es.EventId == EventsDataSeeder.SupernovaConcertEventId)).Should().Be(40_000);
            (await bookingDb.EventSeats.CountAsync(es => es.EventId == EventsDataSeeder.EsportsFinalsEventId)).Should().Be(40_000);
            (await bookingDb.EventSeats.CountAsync(es => onSaleEventIds.Contains(es.EventId))).Should().Be(120_000);
            (await bookingDb.EventSeats.CountAsync()).Should().Be(600_000);

            historicalEventIds = await bookingDb.EventSaleWindows
                .AsNoTracking()
                .Where(w => w.Status == SaleWindowStatus.SoldOut || w.Status == SaleWindowStatus.Ended)
                .Select(w => w.EventId)
                .ToArrayAsync();
            historicalEventIds.Should().HaveCount(8);

            initialHistoricalSoldSeats = await bookingDb.EventSeats
                .CountAsync(es => historicalEventIds.Contains(es.EventId) && es.Status == EventSeatStatus.Sold);
            initialHistoricalOrders = await bookingDb.Orders
                .CountAsync(o => historicalEventIds.Contains(o.EventId));
            initialHistoricalOrderItems = await bookingDb.OrderItems
                .CountAsync(oi => historicalEventIds.Contains(oi.Order.EventId));
            initialHistoricalTickets = await bookingDb.Tickets
                .CountAsync(t => historicalEventIds.Contains(t.Order.EventId));

            initialHistoricalSoldSeats.Should().Be(320_000);
            initialHistoricalOrders.Should().Be(80_000);
            initialHistoricalOrderItems.Should().Be(320_000);
            initialHistoricalTickets.Should().Be(320_000);
        }

        Guid flagshipSeatId = await GetFirstAvailableSeatIdAsync(factory, EventsDataSeeder.FlagshipEventId);
        Guid supernovaSeatId = await GetFirstAvailableSeatIdAsync(factory, EventsDataSeeder.SupernovaConcertEventId);

        using HttpClient userClient = factory.CreateAuthorizedClient(Guid.NewGuid());

        HttpResponseMessage flagshipOrderResp = await userClient.PostAsJsonAsync(
            "/api/v1/orders",
            new CreateOrderRequest(EventsDataSeeder.FlagshipEventId, [flagshipSeatId]));
        flagshipOrderResp.StatusCode.Should().Be(HttpStatusCode.Created);

        HttpResponseMessage supernovaOrderResp = await userClient.PostAsJsonAsync(
            "/api/v1/orders",
            new CreateOrderRequest(EventsDataSeeder.SupernovaConcertEventId, [supernovaSeatId]));
        supernovaOrderResp.StatusCode.Should().Be(HttpStatusCode.Created);

        HttpResponseMessage resetResponse = await anonymousClient.PostAsync("/api/test/events/reset-all-inventory", content: null);
        resetResponse.StatusCode.Should().Be(HttpStatusCode.OK);

        using JsonDocument resetJson = JsonDocument.Parse(await resetResponse.Content.ReadAsStringAsync());
        resetJson.RootElement.GetProperty("resetSeats").GetInt32().Should().Be(2);

        await using (AsyncServiceScope scope = factory.Services.CreateAsyncScope())
        {
            BookingDbContext bookingDb = scope.ServiceProvider.GetRequiredService<BookingDbContext>();

            (await bookingDb.EventSeats.CountAsync(es =>
                onSaleEventIds.Contains(es.EventId) && es.Status != EventSeatStatus.Available)).Should().Be(0);
            (await bookingDb.Orders.CountAsync(o => onSaleEventIds.Contains(o.EventId))).Should().Be(0);
            (await bookingDb.OrderItems.CountAsync(oi => onSaleEventIds.Contains(oi.Order.EventId))).Should().Be(0);
            (await bookingDb.Tickets.CountAsync(t => onSaleEventIds.Contains(t.EventId))).Should().Be(0);

            (await bookingDb.EventSeats.CountAsync(es =>
                historicalEventIds.Contains(es.EventId) && es.Status == EventSeatStatus.Sold))
                .Should().Be(initialHistoricalSoldSeats);
            (await bookingDb.Orders.CountAsync(o => historicalEventIds.Contains(o.EventId)))
                .Should().Be(initialHistoricalOrders);
            (await bookingDb.OrderItems.CountAsync(oi => historicalEventIds.Contains(oi.Order.EventId)))
                .Should().Be(initialHistoricalOrderItems);
            (await bookingDb.Tickets.CountAsync(t => historicalEventIds.Contains(t.EventId)))
                .Should().Be(initialHistoricalTickets);
        }
    }

    private static async Task<Guid> GetFirstAvailableSeatIdAsync(BenchmarkWebAppFactory factory, Guid eventId)
    {
        await using AsyncServiceScope scope = factory.Services.CreateAsyncScope();
        BookingDbContext bookingDb = scope.ServiceProvider.GetRequiredService<BookingDbContext>();
        return await bookingDb.EventSeats
            .AsNoTracking()
            .Where(es => es.EventId == eventId && es.Status == EventSeatStatus.Available)
            .OrderBy(es => es.Id)
            .Select(es => es.Id)
            .FirstAsync();
    }

    private sealed class BenchmarkWebAppFactory(string databaseConnectionString) : WebApplicationFactory<Program>
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseEnvironment("Benchmark");
            builder.UseSetting("ConnectionStrings:Database", databaseConnectionString);
            builder.UseSetting("Seeding:Profile", "Benchmark");
            builder.UseSetting("RateLimiting:Enabled", "false");
            builder.UseSetting("Booking:ExpirationScanner:Enabled", "false");
            builder.UseSetting("Booking:TicketSigningKey", "benchmark-test-ticket-qr-signing-key-at-least-32-bytes!");
            builder.UseSetting("Jwt:SecretKey", "benchmark-test-super-secret-signing-key-at-least-32-bytes!");
            builder.UseSetting("Jwt:Issuer", "TicketFlashSale.IntegrationTests");
            builder.UseSetting("Jwt:Audience", "TicketFlashSale.IntegrationTests.Client");
            builder.UseSetting("Cors:AllowedOrigins:0", "http://localhost:3000");
        }

        public HttpClient CreateAuthorizedClient(Guid userId, string role = "USER")
        {
            using IServiceScope scope = Services.CreateScope();
            ITokenService tokenService = scope.ServiceProvider.GetRequiredService<ITokenService>();
            ApplicationUser user = new()
            {
                Id = userId,
                Email = $"bench-{userId:N}@tfs.vn",
                FullName = "Benchmark Test User"
            };
            (string accessToken, _) = tokenService.GenerateAccessToken(user, role);

            HttpClient client = CreateClient(new WebApplicationFactoryClientOptions
            {
                BaseAddress = new Uri("http://localhost"),
                HandleCookies = false
            });
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
            return client;
        }
    }
}
