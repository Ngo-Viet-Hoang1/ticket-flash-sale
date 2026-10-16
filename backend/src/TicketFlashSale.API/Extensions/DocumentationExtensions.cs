using System.Text.Json.Nodes;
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

            options.AddSchemaTransformer((schema, context, cancellationToken) =>
            {
                Type targetType = Nullable.GetUnderlyingType(context.JsonTypeInfo.Type) ?? context.JsonTypeInfo.Type;

                if (targetType.IsEnum)
                {
                    bool isNullable = context.JsonTypeInfo.Type.IsValueType
                        && Nullable.GetUnderlyingType(context.JsonTypeInfo.Type) is not null;

                    schema.Type = isNullable
                        ? JsonSchemaType.String | JsonSchemaType.Null
                        : JsonSchemaType.String;
                    schema.Enum = Enum.GetNames(targetType)
                        .Select(name => (JsonNode)JsonValue.Create(name)!)
                        .ToList();
                }

                if (schema.Type is JsonSchemaType schemaType
                    && (schemaType & (JsonSchemaType.Integer | JsonSchemaType.Number)) != 0
                    && (schemaType & JsonSchemaType.String) != 0)
                {
                    schema.Type = schemaType & ~JsonSchemaType.String;
                    schema.Pattern = null;
                }

                return Task.CompletedTask;
            });
        });

        return services;
    }
}
