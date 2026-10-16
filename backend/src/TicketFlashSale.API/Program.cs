using Scalar.AspNetCore;
using TicketFlashSale.API.Extensions;
using TicketFlashSale.Modules.Events;
using TicketFlashSale.Modules.Identity;

WebApplicationBuilder builder = WebApplication.CreateBuilder(args);

// API Presentation & Cross-Cutting Infrastructure
builder.Services.AddApiPresentation();
builder.Services.AddApiInfrastructure(builder.Environment, builder.Configuration);
builder.Services.AddApiCors(builder.Configuration);
builder.Services.AddApiAuthentication(builder.Configuration);
builder.Services.AddApiRateLimiting(builder.Configuration);
builder.Services.AddApiDocumentation();

// MediatR & MassTransit
builder.Services.AddApplicationPipelines();

// Module Registrations (Modular Monolith)
builder.Services.AddIdentityModule(builder.Configuration);
builder.Services.AddEventsModule(builder.Configuration);
// builder.Services.AddReservationsModule(builder.Configuration);
// builder.Services.AddOrdersModule(builder.Configuration);
// builder.Services.AddPaymentsModule(builder.Configuration);
// builder.Services.AddTicketsModule(builder.Configuration);

WebApplication app = builder.Build();

await app.UseIdentityDevelopmentSetupAsync();
await app.UseEventsDevelopmentSetupAsync();

// Correlation ID Tracking 
app.Use(async (context, next) =>
{
    const string headerName = "X-Correlation-ID";
    string? correlationId = context.Request.Headers[headerName].FirstOrDefault();

    if (string.IsNullOrWhiteSpace(correlationId))
    {
        correlationId = Guid.CreateVersion7().ToString();
    }

    context.TraceIdentifier = correlationId;
    context.Response.Headers[headerName] = correlationId;

    await next();
});

app.UseExceptionHandler();

if (!app.Environment.IsDevelopment())
{
    app.UseForwardedHeaders();
    app.UseHttpsRedirection();
}

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.MapScalarApiReference();

    app.MapGet("/api/test/error", () =>
    {
        throw new InvalidOperationException("Test exception to verify RFC 7807 ProblemDetails pipeline.");
    })
    .WithName("TestErrorEndpoint");
}

app.UseCors(CorsExtensions.FrontendCorsPolicy);

app.UseAuthentication();
app.UseAuthorization();
app.UseRateLimiter();

app.MapControllers();
app.MapHealthChecks("/healthz/live");
app.MapHealthChecks("/healthz/ready");

app.Run();

public partial class Program;
