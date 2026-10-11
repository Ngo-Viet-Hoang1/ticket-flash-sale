namespace TicketFlashSale.Modules.Identity.Contracts;

public enum LoginPortal
{
    Public = 0,
    Admin = 1
}

public sealed record AuthUserDto(
    Guid Id,
    string Email,
    string FullName,
    string Role);

public sealed record AuthResponseDto(
    string AccessToken,
    int ExpiresIn,
    AuthUserDto User);

public sealed record AuthSessionResult(
    AuthResponseDto Response,
    string RefreshToken,
    DateTimeOffset RefreshTokenExpiresAt);
