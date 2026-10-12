using System.Text;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;

namespace TicketFlashSale.API.Extensions;

/// <summary>
/// Configures JWT Bearer authentication and authorization services for securing API endpoints.
/// </summary>
public static class AuthenticationExtensions
{
    /// <summary>
    /// Adds and configures JWT Bearer authentication with strict token validation parameters.
    /// Fails fast with <see cref="InvalidOperationException"/> if critical JWT settings are missing or insecure.
    /// </summary>
    public static IServiceCollection AddApiAuthentication(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        string? jwtSecretKey = configuration["Jwt:SecretKey"];
        if (string.IsNullOrWhiteSpace(jwtSecretKey) || Encoding.UTF8.GetByteCount(jwtSecretKey) < 32)
        {
            throw new InvalidOperationException(
                "JWT SecretKey is missing or shorter than 256 bits (32 bytes). " +
                "Configure a secure 'Jwt:SecretKey' in appsettings or environment variables.");
        }

        string? jwtIssuer = configuration["Jwt:Issuer"];
        if (string.IsNullOrWhiteSpace(jwtIssuer))
        {
            throw new InvalidOperationException("JWT Issuer is not configured. Specify 'Jwt:Issuer'.");
        }

        string? jwtAudience = configuration["Jwt:Audience"];
        if (string.IsNullOrWhiteSpace(jwtAudience))
        {
            throw new InvalidOperationException("JWT Audience is not configured. Specify 'Jwt:Audience'.");
        }

        services.AddAuthentication(options =>
        {
            options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
            options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
        })
        .AddJwtBearer(options =>
        {
            // Disable legacy Microsoft SOAP/XML URI claim remapping so 'sub', 'name', and 'role' stay 1:1 with the JWT payload.
            options.MapInboundClaims = false;
            options.RequireHttpsMetadata = false;
            options.SaveToken = true;
            options.TokenValidationParameters = new TokenValidationParameters
            {
                ValidateIssuerSigningKey = true,
                IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtSecretKey)),
                ValidateIssuer = true,
                ValidIssuer = jwtIssuer,
                ValidateAudience = true,
                ValidAudience = jwtAudience,
                ValidateLifetime = true,
                ClockSkew = TimeSpan.Zero,
                NameClaimType = "name",
                RoleClaimType = "role"
            };
        });

        services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
            .Configure<TimeProvider>((options, timeProvider) =>
            {
                options.TimeProvider = timeProvider;
                options.TokenValidationParameters.LifetimeValidator = (notBefore, expires, _, parameters) =>
                {
                    DateTime utcNow = timeProvider.GetUtcNow().UtcDateTime;
                    if (parameters.RequireExpirationTime && !expires.HasValue)
                    {
                        return false;
                    }

                    if (expires.HasValue && utcNow >= expires.Value.Add(parameters.ClockSkew))
                    {
                        return false;
                    }

                    if (notBefore.HasValue && utcNow < notBefore.Value.Subtract(parameters.ClockSkew))
                    {
                        return false;
                    }

                    return true;
                };
            });

        services.AddAuthorization();

        return services;
    }
}
