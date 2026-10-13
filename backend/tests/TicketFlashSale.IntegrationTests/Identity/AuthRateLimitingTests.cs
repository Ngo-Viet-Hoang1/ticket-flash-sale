using System.Net;
using System.Net.Http.Json;

namespace TicketFlashSale.IntegrationTests.Identity;

public sealed class AuthRateLimitingTests(AuthRateLimitWebAppFactory factory)
    : IClassFixture<AuthRateLimitWebAppFactory>
{
    [Fact]
    public async Task AuthEndpoints_ExceedingPermitLimit_ShouldReturn429WithRetryAfterAndProblemDetails()
    {
        using var client = factory.CreateHttpsClient();

        for (var i = 1; i <= 3; i++)
        {
            var resp = await client.PostAsJsonAsync("/api/v1/auth/login", new
            {
                email = "ratelimit@tfs.vn",
                password = "WrongPassword@123"
            });
            resp.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        }

        var blockedResponse = await client.PostAsJsonAsync("/api/v1/auth/login", new
        {
            email = "ratelimit@tfs.vn",
            password = "WrongPassword@123"
        });

        blockedResponse.StatusCode.Should().Be(HttpStatusCode.TooManyRequests);
        blockedResponse.Headers.Contains("Retry-After").Should().BeTrue();
        blockedResponse.Content.Headers.ContentType?.MediaType.Should().Be("application/problem+json");

        var problem = await AuthTestHelper.ReadProblemDetailsAsync(blockedResponse);
        problem.Status.Should().Be(429);
        problem.Extensions.TryGetValue("code", out var code).Should().BeTrue();
        code?.ToString().Should().Be("RATE_LIMIT_EXCEEDED");
    }
}
