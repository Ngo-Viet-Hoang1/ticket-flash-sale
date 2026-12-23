using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace TicketFlashSale.API.Extensions;

public static class RateLimitingExtensions
{
    public const string AuthPolicyName = "auth-sliding";
    public const string PublicReadPolicyName = "public-read-sliding";
    private const string _correlationIdHeader = "X-Correlation-ID";

    public static IServiceCollection AddApiRateLimiting(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        bool enabled = configuration.GetValue("RateLimiting:Enabled", true);

        var authPermitLimit = configuration.GetValue("RateLimiting:AuthPermitLimit", 10);
        var authWindowSeconds = configuration.GetValue("RateLimiting:AuthWindowSeconds", 60);
        var authSegmentsPerWindow = configuration.GetValue("RateLimiting:AuthSegmentsPerWindow", 4);

        var publicReadPermitLimit = configuration.GetValue("RateLimiting:PublicReadPermitLimit", 120);
        var publicReadWindowSeconds = configuration.GetValue("RateLimiting:PublicReadWindowSeconds", 60);
        var publicReadSegmentsPerWindow = configuration.GetValue("RateLimiting:PublicReadSegmentsPerWindow", 4);

        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;

            options.OnRejected = async (context, cancellationToken) =>
            {
                var httpContext = context.HttpContext;
                var traceId = httpContext.TraceIdentifier;
                httpContext.Response.Headers[_correlationIdHeader] = traceId;
                httpContext.Response.StatusCode = StatusCodes.Status429TooManyRequests;

                var retryAfterSeconds = context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter)
                    ? Math.Max(1, (int)Math.Ceiling(retryAfter.TotalSeconds))
                    : Math.Max(1, (int)Math.Ceiling((double)authWindowSeconds / Math.Max(1, authSegmentsPerWindow)));
                httpContext.Response.Headers.RetryAfter =
                    retryAfterSeconds.ToString(System.Globalization.CultureInfo.InvariantCulture);

                var timeProvider = httpContext.RequestServices.GetService<TimeProvider>() ?? TimeProvider.System;
                var problemDetails = new ProblemDetails
                {
                    Status = StatusCodes.Status429TooManyRequests,
                    Title = "Too Many Requests",
                    Type = "https://tools.ietf.org/html/rfc6585#section-4",
                    Instance = httpContext.Request.Path,
                    Detail = "Too many requests. Please wait before trying again."
                };

                problemDetails.Extensions["code"] = "RATE_LIMIT_EXCEEDED";
                problemDetails.Extensions["traceId"] = traceId;
                problemDetails.Extensions["timestamp"] = timeProvider.GetUtcNow();

                await httpContext.Response.WriteAsJsonAsync(
                    problemDetails,
                    options: null,
                    contentType: "application/problem+json",
                    cancellationToken: cancellationToken);
            };

            options.AddPolicy(AuthPolicyName, httpContext =>
                enabled
                    ? CreateSlidingWindowPartition(
                        httpContext,
                        "auth",
                        authPermitLimit,
                        authWindowSeconds,
                        authSegmentsPerWindow)
                    : RateLimitPartition.GetNoLimiter("disabled"));

            options.AddPolicy(PublicReadPolicyName, httpContext =>
                enabled
                    ? CreateSlidingWindowPartition(
                        httpContext,
                        "public",
                        publicReadPermitLimit,
                        publicReadWindowSeconds,
                        publicReadSegmentsPerWindow)
                    : RateLimitPartition.GetNoLimiter("disabled"));
        });

        return services;
    }

    private static RateLimitPartition<string> CreateSlidingWindowPartition(
        HttpContext httpContext,
        string prefix,
        int permitLimit,
        int windowSeconds,
        int segmentsPerWindow)
    {
        var clientIp = httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";
        var partitionKey = $"{prefix}:{clientIp}";

        return RateLimitPartition.GetSlidingWindowLimiter(
            partitionKey,
            _ => new SlidingWindowRateLimiterOptions
            {
                PermitLimit = Math.Max(1, permitLimit),
                Window = TimeSpan.FromSeconds(Math.Max(1, windowSeconds)),
                SegmentsPerWindow = Math.Max(1, segmentsPerWindow),
                QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
                QueueLimit = 0,
                AutoReplenishment = true
            });
    }
}
