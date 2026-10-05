using Microsoft.OpenApi;

namespace TicketFlashSale.API.Extensions;

public static class DocumentationExtensions
{
    public static IServiceCollection AddApiDocumentation(this IServiceCollection services)
    {
        services.AddOpenApi(options =>
        {
            options.AddDocumentTransformer((document, context, cancellationToken) =>
            {
                document.Info ??= new OpenApiInfo();
                document.Info.Title = "TicketFlashSale API";
                document.Info.Version = "v1";
                document.Info.Description = "High-throughput, crash-resistant flash sale ticketing platform";

                document.Components ??= new OpenApiComponents();
                document.Components.SecuritySchemes ??= new Dictionary<string, IOpenApiSecurityScheme>();
                document.Components.SecuritySchemes["Bearer"] = new OpenApiSecurityScheme
                {
                    Type = SecuritySchemeType.Http,
                    Scheme = "bearer",
                    BearerFormat = "JWT",
                    Description = "Enter your JWT Bearer token to authorize requests."
                };

                return Task.CompletedTask;
            });
        });

        return services;
    }
}
