using Google.Apis.Auth;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using TicketFlashSale.Modules.Identity.Features.Common;
using TicketFlashSale.Modules.Identity.Options;
using TicketFlashSale.Shared.Exceptions;

namespace TicketFlashSale.Modules.Identity.Services;

internal sealed class GoogleTokenValidator(
    IOptions<GoogleAuthOptions> options,
    ILogger<GoogleTokenValidator> logger) : IGoogleTokenValidator
{
    public async Task<GoogleUserPayload> ValidateAsync(string idToken, CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();

        string clientId = options.Value.ClientId;
        if (string.IsNullOrWhiteSpace(clientId))
        {
            throw new ServiceUnavailableException(
                "Auth.GoogleNotConfigured",
                "Google authentication is not configured.");
        }

        var validationSettings = new GoogleJsonWebSignature.ValidationSettings
        {
            Audience = [clientId]
        };

        try
        {
            GoogleJsonWebSignature.Payload payload = await GoogleJsonWebSignature.ValidateAsync(idToken, validationSettings);

            return new GoogleUserPayload(
                Subject: payload.Subject,
                Email: payload.Email,
                EmailVerified: payload.EmailVerified,
                Name: payload.Name ?? payload.Email);
        }
        catch (InvalidJwtException ex)
        {
            logger.LogWarning(ex, "Invalid Google ID token supplied: {Message}", ex.Message);
            throw new UnauthorizedException(
                IdentityErrorCodes.InvalidCredentials,
                "Google ID token is invalid, expired, or was not issued for this application.");
        }
        catch (Exception ex) when (ex is not UnauthorizedException && ex is not ServiceUnavailableException && ex is not OperationCanceledException)
        {
            logger.LogError(ex, "Unexpected error validating Google ID token: {Message}", ex.Message);
            throw new ServiceUnavailableException(
                "Auth.GoogleUnavailable",
                "Unable to verify authentication with Google at this time.");
        }
    }
}
