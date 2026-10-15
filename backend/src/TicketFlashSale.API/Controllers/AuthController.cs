using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using TicketFlashSale.API.Extensions;
using TicketFlashSale.API.Services;
using TicketFlashSale.Modules.Identity.Contracts;
using TicketFlashSale.Modules.Identity.Features.GetMe;
using TicketFlashSale.Modules.Identity.Features.GoogleLogin;
using TicketFlashSale.Modules.Identity.Features.Login;
using TicketFlashSale.Modules.Identity.Features.Logout;
using TicketFlashSale.Modules.Identity.Features.Refresh;
using TicketFlashSale.Modules.Identity.Features.Register;
using TicketFlashSale.Shared.Contracts;

namespace TicketFlashSale.API.Controllers;

[ApiController]
[Route("api/v1/auth")]
public sealed class AuthController(
    ISender sender,
    IExecutionContextAccessor executionContext,
    AuthCookieService cookieService) : ControllerBase
{
    public sealed record RegisterRequest(string Email, string Password, string FullName);
    public sealed record LoginRequest(string Email, string Password);
    public sealed record GoogleLoginRequest(string IdToken);

    [HttpPost("register")]
    [AllowAnonymous]
    [EnableRateLimiting(RateLimitingExtensions.AuthPolicyName)]
    [ProducesResponseType<AuthUserDto>(StatusCodes.Status201Created)]
    public async Task<IActionResult> Register([FromBody] RegisterRequest request, CancellationToken ct)
    {
        AuthUserDto dto = await sender.Send(new RegisterCommand(request.Email, request.Password, request.FullName), ct);
        return CreatedAtAction(nameof(GetMe), dto);
    }

    [HttpPost("login")]
    [AllowAnonymous]
    [EnableRateLimiting(RateLimitingExtensions.AuthPolicyName)]
    [ProducesResponseType<AuthResponseDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Login([FromBody] LoginRequest request, CancellationToken ct)
    {
        AuthSessionResult result = await sender.Send(
            new LoginCommand(request.Email, request.Password, LoginPortal.Public), ct);
        cookieService.SetRefreshTokenCookie(Request, Response, result.RefreshToken, result.RefreshTokenExpiresAt);
        return Ok(result.Response);
    }

    [HttpPost("google")]
    [AllowAnonymous]
    [EnableRateLimiting(RateLimitingExtensions.AuthPolicyName)]
    [ProducesResponseType<AuthResponseDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> GoogleLogin([FromBody] GoogleLoginRequest request, CancellationToken ct)
    {
        AuthSessionResult result = await sender.Send(new GoogleLoginCommand(request.IdToken), ct);
        cookieService.SetRefreshTokenCookie(Request, Response, result.RefreshToken, result.RefreshTokenExpiresAt);
        return Ok(result.Response);
    }

    [HttpPost("admin/login")]
    [AllowAnonymous]
    [EnableRateLimiting(RateLimitingExtensions.AuthPolicyName)]
    [ProducesResponseType<AuthResponseDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> AdminLogin([FromBody] LoginRequest request, CancellationToken ct)
    {
        AuthSessionResult result = await sender.Send(
            new LoginCommand(request.Email, request.Password, LoginPortal.Admin), ct);
        cookieService.SetRefreshTokenCookie(Request, Response, result.RefreshToken, result.RefreshTokenExpiresAt);
        return Ok(result.Response);
    }

    [HttpPost("refresh")]
    [AllowAnonymous]
    [EnableRateLimiting(RateLimitingExtensions.AuthPolicyName)]
    [ProducesResponseType<AuthResponseDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Refresh(CancellationToken ct)
    {
        cookieService.EnsureValidOrigin(Request);
        string? rawToken = cookieService.ReadRefreshToken(Request);

        try
        {
            AuthSessionResult result = await sender.Send(new RefreshCommand(rawToken), ct);
            cookieService.SetRefreshTokenCookie(Request, Response, result.RefreshToken, result.RefreshTokenExpiresAt);
            return Ok(result.Response);
        }
        catch
        {
            cookieService.ClearRefreshTokenCookie(Request, Response);
            throw;
        }
    }

    [HttpPost("logout")]
    [AllowAnonymous]
    [EnableRateLimiting(RateLimitingExtensions.AuthPolicyName)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Logout(CancellationToken ct)
    {
        cookieService.EnsureValidOrigin(Request);
        string? rawToken = cookieService.ReadRefreshToken(Request);

        await sender.Send(new LogoutCommand(rawToken), ct);
        cookieService.ClearRefreshTokenCookie(Request, Response);
        return NoContent();
    }

    [HttpGet("me")]
    [Authorize]
    [ProducesResponseType<AuthUserDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetMe(CancellationToken ct)
    {
        AuthUserDto dto = await sender.Send(new GetCurrentUserQuery(executionContext.UserId), ct);
        return Ok(dto);
    }
}
