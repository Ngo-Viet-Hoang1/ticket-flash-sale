using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Mvc;
using TicketFlashSale.API.HealthChecks;
using TicketFlashSale.API.Middleware;

namespace TicketFlashSale.API.Extensions;

/// <summary>
/// Presentation layer configuration extensions including controllers, JSON serializer options,
/// RFC 7807 ModelBinding error responses, and exception handling.
/// </summary>
public static class PresentationExtensions
{
    private const string _correlationIdHeader = "X-Correlation-ID";

    /// <summary>
    /// Registers presentation services, standard JSON serialization (camelCase, string enums),
    /// custom RFC 7807 InvalidModelState response factory, global exception handling, and health checks.
    /// </summary>
    public static IServiceCollection AddApiPresentation(this IServiceCollection services)
    {
        services.AddControllers()
            .AddJsonOptions(options =>
            {
                options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter());
                options.JsonSerializerOptions.PropertyNamingPolicy = JsonNamingPolicy.CamelCase;
                options.JsonSerializerOptions.DictionaryKeyPolicy = JsonNamingPolicy.CamelCase;
            })
            .ConfigureApiBehaviorOptions(options =>
            {
                options.InvalidModelStateResponseFactory = context =>
                {
                    var traceId = context.HttpContext.TraceIdentifier;
                    context.HttpContext.Response.Headers[_correlationIdHeader] = traceId;

                    var timeProvider = context.HttpContext.RequestServices.GetService<TimeProvider>() ?? TimeProvider.System;

                    var problemDetails = new ValidationProblemDetails(context.ModelState)
                    {
                        Status = StatusCodes.Status400BadRequest,
                        Title = "Validation Error",
                        Type = "https://tools.ietf.org/html/rfc7807#section-6.5.1",
                        Instance = context.HttpContext.Request.Path,
                        Detail = "One or more validation failures occurred."
                    };

                    problemDetails.Extensions["traceId"] = traceId;
                    problemDetails.Extensions["code"] = "VALIDATION_FAILED";
                    problemDetails.Extensions["timestamp"] = timeProvider.GetUtcNow();

                    return new BadRequestObjectResult(problemDetails)
                    {
                        ContentTypes = { "application/problem+json" }
                    };
                };
            });

        services.AddProblemDetails();
        services.AddExceptionHandler<GlobalExceptionHandler>();
        services.AddHealthChecks()
            .AddCheck<PostgresHealthCheck>("postgresql", tags: ["ready"]);

        return services;
    }
}
