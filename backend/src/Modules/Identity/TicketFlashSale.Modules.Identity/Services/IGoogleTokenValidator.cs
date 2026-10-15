namespace TicketFlashSale.Modules.Identity.Services;

internal sealed record GoogleUserPayload(
    string Subject,
    string Email,
    bool EmailVerified,
    string Name);

internal interface IGoogleTokenValidator
{
    Task<GoogleUserPayload> ValidateAsync(string idToken, CancellationToken ct = default);
}
