using TicketFlashSale.Shared.Exceptions;

namespace TicketFlashSale.API.Services;

public sealed class AuthCookieService(
    IConfiguration configuration,
    IHostEnvironment environment)
{
    public const string RefreshTokenCookieName = "tfs_refresh_token";
    private const string AuthCookiePath = "/api/v1/auth";

    public string? ReadRefreshToken(HttpRequest request) =>
        request.Cookies.TryGetValue(RefreshTokenCookieName, out string? token) ? token : null;

    public void SetRefreshTokenCookie(
        HttpRequest request,
        HttpResponse response,
        string refreshToken,
        DateTimeOffset expiresAt)
    {
        response.Cookies.Append(RefreshTokenCookieName, refreshToken, BuildCookieOptions(request, expiresAt));
    }

    public void ClearRefreshTokenCookie(HttpRequest request, HttpResponse response)
    {
        response.Cookies.Delete(RefreshTokenCookieName, BuildCookieOptions(request, expiresAt: null));
    }

    public void EnsureValidOrigin(HttpRequest request)
    {
        string? origin = request.Headers.Origin.FirstOrDefault();
        if (string.IsNullOrWhiteSpace(origin))
        {
            string? referer = request.Headers.Referer.FirstOrDefault();
            if (!string.IsNullOrWhiteSpace(referer) && Uri.TryCreate(referer, UriKind.Absolute, out Uri? refererUri))
            {
                origin = $"{refererUri.Scheme}://{refererUri.Authority}";
            }
        }

        if (string.IsNullOrWhiteSpace(origin))
        {
            return;
        }

        string selfOrigin = $"{request.Scheme}://{request.Host}";
        if (string.Equals(origin, selfOrigin, StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        string[] allowedOrigins = configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [];
        if (allowedOrigins.Any(allowed => string.Equals(allowed, origin, StringComparison.OrdinalIgnoreCase)))
        {
            return;
        }

        throw new ForbiddenException(
            "Auth.CsrfOriginRejected",
            "Request origin is not authorized for cookie authentication.");
    }

    private CookieOptions BuildCookieOptions(HttpRequest request, DateTimeOffset? expiresAt) =>
        new()
        {
            HttpOnly = true,
            Secure = environment.IsDevelopment() ? request.IsHttps : true,
            SameSite = SameSiteMode.Lax,
            Path = AuthCookiePath,
            IsEssential = true,
            Expires = expiresAt
        };
}
