using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using TicketFlashSale.Modules.Identity.Contracts;
using TicketFlashSale.Modules.Identity.Data.Entities;
using TicketFlashSale.Modules.Identity.Options;

namespace TicketFlashSale.Modules.Identity.Services;

internal interface ITokenService
{
    (string AccessToken, int ExpiresInSeconds) GenerateAccessToken(ApplicationUser user, string role);
    string GenerateRefreshTokenRaw();
    string HashRefreshToken(string rawToken);
    DateTimeOffset GetRefreshTokenExpiresAt();
}

internal sealed class JwtTokenService(
    IOptions<JwtOptions> jwtOptions,
    TimeProvider timeProvider) : ITokenService
{
    private readonly JwtOptions _options = jwtOptions.Value;
    private static readonly JsonWebTokenHandler TokenHandler = new();

    public (string AccessToken, int ExpiresInSeconds) GenerateAccessToken(ApplicationUser user, string role)
    {
        DateTimeOffset now = timeProvider.GetUtcNow();
        DateTimeOffset expiresAt = now.AddMinutes(_options.AccessTokenExpirationMinutes);
        SymmetricSecurityKey key = new(Encoding.UTF8.GetBytes(_options.SecretKey));
        SigningCredentials credentials = new(key, SecurityAlgorithms.HmacSha256);

        Dictionary<string, object> claims = new()
        {
            [JwtRegisteredClaimNames.Sub] = user.Id.ToString(),
            [JwtRegisteredClaimNames.Email] = user.Email ?? string.Empty,
            [JwtRegisteredClaimNames.Name] = user.FullName,
            ["role"] = role,
            [JwtRegisteredClaimNames.Jti] = Guid.CreateVersion7(now).ToString()
        };

        SecurityTokenDescriptor descriptor = new()
        {
            Issuer = _options.Issuer,
            Audience = _options.Audience,
            Claims = claims,
            IssuedAt = now.UtcDateTime,
            NotBefore = now.UtcDateTime,
            Expires = expiresAt.UtcDateTime,
            SigningCredentials = credentials
        };

        string token = TokenHandler.CreateToken(descriptor);
        return (token, _options.AccessTokenExpirationMinutes * 60);
    }

    public string GenerateRefreshTokenRaw() =>
        Convert.ToBase64String(RandomNumberGenerator.GetBytes(64));

    public string HashRefreshToken(string rawToken)
    {
        byte[] bytes = Encoding.UTF8.GetBytes(rawToken);
        byte[] hash = SHA256.HashData(bytes);
        return Convert.ToHexStringLower(hash);
    }

    public DateTimeOffset GetRefreshTokenExpiresAt() =>
        timeProvider.GetUtcNow().AddDays(_options.RefreshTokenExpirationDays);
}
