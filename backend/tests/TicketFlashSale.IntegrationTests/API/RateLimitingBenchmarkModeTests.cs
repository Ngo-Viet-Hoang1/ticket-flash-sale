using System.Net;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using TicketFlashSale.IntegrationTests.Booking;

namespace TicketFlashSale.IntegrationTests.API;

[Collection(BookingOrdersCollectionDefinition.Name)]
public sealed class RateLimitingBenchmarkModeTests(BookingOrdersFixture fixture)
{
    [Fact]
    public async Task PublicEndpoints_WhenRateLimitingDisabled_ShouldNotReturn429Across160Requests()
    {
        using WebApplicationFactory<Program> factory = fixture.AtomicCas.WithWebHostBuilder(b =>
            b.UseSetting("RateLimiting:Enabled", "false")
             .UseSetting("RateLimiting:PublicReadPermitLimit", "5"));

        using HttpClient client = factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost"),
            HandleCookies = false
        });

        int tooManyRequestsCount = 0;
        for (int i = 0; i < 160; i++)
        {
            HttpResponseMessage response = await client.GetAsync("/api/v1/events");
            if (response.StatusCode == HttpStatusCode.TooManyRequests)
            {
                tooManyRequestsCount++;
            }

            response.StatusCode.Should().Be(HttpStatusCode.OK);
        }

        tooManyRequestsCount.Should().Be(0);
    }
}
