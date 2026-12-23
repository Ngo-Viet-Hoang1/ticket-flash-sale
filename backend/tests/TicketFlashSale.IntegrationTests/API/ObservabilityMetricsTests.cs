using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using TicketFlashSale.IntegrationTests.Booking;
using TicketFlashSale.Modules.Booking.Contracts;
using TicketFlashSale.Modules.Events.Data;

namespace TicketFlashSale.IntegrationTests.API;

[Collection(BookingOrdersCollectionDefinition.Name)]
public sealed class ObservabilityMetricsTests(BookingOrdersFixture fixture)
{
    [Fact]
    public async Task GetMetrics_AfterEventsAndOrderConflict_ShouldReturnPrometheusMetrics()
    {
        try
        {
            using HttpClient publicClient = fixture.AtomicCas.CreateClient(new WebApplicationFactoryClientOptions
            {
                BaseAddress = new Uri("https://localhost"),
                HandleCookies = false
            });
            using HttpClient user1Client = fixture.AtomicCas.CreateAuthorizedClient(Guid.NewGuid());
            using HttpClient user2Client = fixture.AtomicCas.CreateAuthorizedClient(Guid.NewGuid());

            HttpResponseMessage eventsResponse = await publicClient.GetAsync("/api/v1/events");
            eventsResponse.StatusCode.Should().Be(HttpStatusCode.OK);

            IReadOnlyList<Guid> seats = await fixture.AtomicCas.GetAvailableSeatIdsAsync(1);
            seats.Should().ContainSingle();

            CreateOrderRequest request = new(EventsDataSeeder.FlagshipEventId, [seats[0]]);

            HttpResponseMessage firstOrderResponse = await user1Client.PostAsJsonAsync("/api/v1/orders", request);
            firstOrderResponse.StatusCode.Should().Be(HttpStatusCode.Created);

            HttpResponseMessage conflictOrderResponse = await user2Client.PostAsJsonAsync("/api/v1/orders", request);
            conflictOrderResponse.StatusCode.Should().Be(HttpStatusCode.Conflict);

            HttpResponseMessage metricsResponse = await publicClient.GetAsync("/metrics");
            metricsResponse.StatusCode.Should().Be(HttpStatusCode.OK);
            metricsResponse.Content.Headers.ContentType?.MediaType.Should().Be("text/plain");

            string body = await metricsResponse.Content.ReadAsStringAsync();
            body.Should().Contain("tfs_booking_seat_hold_duration_ms");
            body.Should().Contain("tfs_booking_order_hold_conflict_total");
            body.Should().Contain("http_server_request_duration");
            body.Should().Contain("db_client_connection_count");
        }
        finally
        {
            await fixture.AtomicCas.ResetFlagshipInventoryAsync();
        }
    }

    [Fact]
    public async Task GetMetrics_WhenPrometheusDisabled_ShouldReturn404NotFound()
    {
        using WebApplicationFactory<Program> factory = fixture.AtomicCas.WithWebHostBuilder(b =>
            b.UseSetting("Observability:Prometheus:Enabled", "false"));
        using HttpClient client = factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost"),
            HandleCookies = false
        });

        HttpResponseMessage response = await client.GetAsync("/metrics");

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }
}
