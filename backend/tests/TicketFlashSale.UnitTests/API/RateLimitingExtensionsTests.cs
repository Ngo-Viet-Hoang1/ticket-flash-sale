using System.Net;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using TicketFlashSale.API.Extensions;

namespace TicketFlashSale.UnitTests.API;

public sealed class RateLimitingExtensionsTests
{
    [Theory]
    [InlineData(RateLimitingExtensions.AuthPolicyName)]
    [InlineData(RateLimitingExtensions.PublicReadPolicyName)]
    public async Task AddApiRateLimiting_WhenDisabled_ShouldUseNoLimiterBeyondPermitLimit(string policyName)
    {
        IConfiguration configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["RateLimiting:Enabled"] = "false",
                ["RateLimiting:AuthPermitLimit"] = "2",
                ["RateLimiting:PublicReadPermitLimit"] = "2"
            })
            .Build();

        ServiceCollection services = new();
        services.AddLogging();
        services.AddApiRateLimiting(configuration);

        await using ServiceProvider sp = services.BuildServiceProvider();
        ApplicationBuilder app = new(sp);
        app.UseRateLimiter();
        app.Run(context =>
        {
            context.Response.StatusCode = StatusCodes.Status200OK;
            return Task.CompletedTask;
        });

        RequestDelegate pipeline = app.Build();
        Endpoint endpoint = new(
            _ => Task.CompletedTask,
            new EndpointMetadataCollection(new EnableRateLimitingAttribute(policyName)),
            policyName);

        for (int i = 0; i < 20; i++)
        {
            DefaultHttpContext httpContext = new()
            {
                RequestServices = sp
            };
            httpContext.Connection.RemoteIpAddress = IPAddress.Loopback;
            httpContext.Response.Body = new MemoryStream();
            httpContext.SetEndpoint(endpoint);

            await pipeline(httpContext);

            httpContext.Response.StatusCode.Should().Be(StatusCodes.Status200OK);
        }
    }

    [Fact]
    public async Task AddApiRateLimiting_WhenEnabled_ShouldRejectBeyondPermitLimit()
    {
        IConfiguration configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["RateLimiting:Enabled"] = "true",
                ["RateLimiting:PublicReadPermitLimit"] = "2",
                ["RateLimiting:PublicReadWindowSeconds"] = "60",
                ["RateLimiting:PublicReadSegmentsPerWindow"] = "4"
            })
            .Build();

        ServiceCollection services = new();
        services.AddLogging();
        services.AddApiRateLimiting(configuration);

        await using ServiceProvider sp = services.BuildServiceProvider();
        ApplicationBuilder app = new(sp);
        app.UseRateLimiter();
        app.Run(context =>
        {
            context.Response.StatusCode = StatusCodes.Status200OK;
            return Task.CompletedTask;
        });

        RequestDelegate pipeline = app.Build();
        Endpoint endpoint = new(
            _ => Task.CompletedTask,
            new EndpointMetadataCollection(new EnableRateLimitingAttribute(RateLimitingExtensions.PublicReadPolicyName)),
            RateLimitingExtensions.PublicReadPolicyName);

        int[] statuses = new int[4];
        for (int i = 0; i < statuses.Length; i++)
        {
            DefaultHttpContext httpContext = new()
            {
                RequestServices = sp
            };
            httpContext.Connection.RemoteIpAddress = IPAddress.Loopback;
            httpContext.Response.Body = new MemoryStream();
            httpContext.SetEndpoint(endpoint);

            await pipeline(httpContext);
            statuses[i] = httpContext.Response.StatusCode;
        }

        statuses[0].Should().Be(StatusCodes.Status200OK);
        statuses[1].Should().Be(StatusCodes.Status200OK);
        statuses[2].Should().Be(StatusCodes.Status429TooManyRequests);
        statuses[3].Should().Be(StatusCodes.Status429TooManyRequests);
    }
}
