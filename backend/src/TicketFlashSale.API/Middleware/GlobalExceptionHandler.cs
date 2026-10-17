using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using TicketFlashSale.Shared.Exceptions;

namespace TicketFlashSale.API.Middleware;

/// <summary>
/// Global exception handler translating domain and unhandled exceptions into RFC 7807 ProblemDetails responses.
/// </summary>
public sealed class GlobalExceptionHandler(
    IProblemDetailsService problemDetailsService,
    ILogger<GlobalExceptionHandler> logger,
    IHostEnvironment environment,
    TimeProvider timeProvider) : IExceptionHandler
{
    private const string _correlationIdHeader = "X-Correlation-ID";

    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        if (httpContext.Response.HasStarted)
        {
            logger.LogWarning("Response has already started, skipping ProblemDetails execution.");
            return false;
        }

        var traceId = httpContext.TraceIdentifier;
        httpContext.Response.Headers[_correlationIdHeader] = traceId;

        var problemDetails = new ProblemDetails
        {
            Instance = httpContext.Request.Path
        };

        switch (exception)
        {
            case ValidationException validationEx:
                problemDetails.Status = StatusCodes.Status400BadRequest;
                problemDetails.Title = "Validation Error";
                problemDetails.Type = "https://tools.ietf.org/html/rfc7807#section-6.5.1";
                problemDetails.Detail = validationEx.Message;
                problemDetails.Extensions["code"] = validationEx.Code;
                problemDetails.Extensions["errors"] = validationEx.Errors;
                break;

            case BusinessRuleException businessEx:
                problemDetails.Status = StatusCodes.Status400BadRequest;
                problemDetails.Title = "Business Rule Violation";
                problemDetails.Type = "https://tools.ietf.org/html/rfc7807#section-6.5.1";
                problemDetails.Detail = businessEx.Message;
                problemDetails.Extensions["code"] = businessEx.Code;
                break;

            case NotFoundException notFoundEx:
                problemDetails.Status = StatusCodes.Status404NotFound;
                problemDetails.Title = "Not Found";
                problemDetails.Type = "https://tools.ietf.org/html/rfc7807#section-6.5.4";
                problemDetails.Detail = notFoundEx.Message;
                problemDetails.Extensions["code"] = notFoundEx.Code;
                break;

            case ConflictException conflictEx:
                problemDetails.Status = StatusCodes.Status409Conflict;
                problemDetails.Title = "Conflict";
                problemDetails.Type = "https://tools.ietf.org/html/rfc7807#section-6.5.8";
                problemDetails.Detail = conflictEx.Message;
                problemDetails.Extensions["code"] = conflictEx.Code;
                break;

            case ForbiddenException forbiddenEx:
                problemDetails.Status = StatusCodes.Status403Forbidden;
                problemDetails.Title = "Forbidden";
                problemDetails.Type = "https://tools.ietf.org/html/rfc7807#section-6.5.3";
                problemDetails.Detail = forbiddenEx.Message;
                problemDetails.Extensions["code"] = forbiddenEx.Code;
                break;

            case UnauthorizedException unauthorizedEx:
                problemDetails.Status = StatusCodes.Status401Unauthorized;
                problemDetails.Title = "Unauthorized";
                problemDetails.Type = "https://tools.ietf.org/html/rfc7235#section-3.1";
                problemDetails.Detail = unauthorizedEx.Message;
                problemDetails.Extensions["code"] = unauthorizedEx.Code;
                break;

            case ServiceUnavailableException unavailableEx:
                problemDetails.Status = StatusCodes.Status503ServiceUnavailable;
                problemDetails.Title = "Service Unavailable";
                problemDetails.Type = "https://tools.ietf.org/html/rfc7231#section-6.6.4";
                problemDetails.Detail = unavailableEx.Message;
                problemDetails.Extensions["code"] = unavailableEx.Code;
                break;

            default:
                problemDetails.Status = StatusCodes.Status500InternalServerError;
                problemDetails.Title = "Internal Server Error";
                problemDetails.Type = "https://tools.ietf.org/html/rfc7807#section-6.6.1";
                problemDetails.Detail = environment.IsDevelopment()
                    ? $"{exception.GetType().Name}: {exception.Message}"
                    : "An unexpected error occurred. Please contact system support with your TraceId.";
                problemDetails.Extensions["code"] = "INTERNAL_SERVER_ERROR";

                if (environment.IsDevelopment())
                {
                    problemDetails.Extensions["stackTrace"] = exception.StackTrace;
                }
                break;
        }

        var statusCode = problemDetails.Status.Value;

        if (statusCode >= StatusCodes.Status500InternalServerError)
        {
            logger.LogError(
                exception,
                "Unhandled exception occurred while processing request on {Path}. TraceId: {TraceId}",
                httpContext.Request.Path,
                traceId);
        }
        else
        {
            logger.LogWarning(
                "Client/Business exception on {Path}: [{StatusCode} - {Code}] {Message}. TraceId: {TraceId}",
                httpContext.Request.Path,
                statusCode,
                problemDetails.Extensions["code"],
                exception.Message,
                traceId);
        }

        problemDetails.Extensions["traceId"] = traceId;
        problemDetails.Extensions["timestamp"] = timeProvider.GetUtcNow();

        httpContext.Response.StatusCode = statusCode;

        return await problemDetailsService.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            ProblemDetails = problemDetails,
            Exception = exception
        });
    }
}
