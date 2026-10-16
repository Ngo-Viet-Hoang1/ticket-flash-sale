using FluentValidation;
using MediatR;
using Microsoft.AspNetCore.Identity;
using TicketFlashSale.Modules.Identity.Contracts;
using TicketFlashSale.Modules.Identity.Data;
using TicketFlashSale.Modules.Identity.Data.Entities;
using TicketFlashSale.Modules.Identity.Features.Common;
using TicketFlashSale.Modules.Identity.Services;
using TicketFlashSale.Shared.Exceptions;

namespace TicketFlashSale.Modules.Identity.Features.Login;

public sealed record LoginCommand(
    string Email,
    string Password,
    LoginPortal Portal = LoginPortal.Public) : IRequest<AuthSessionResult>;

internal sealed class LoginCommandValidator : AbstractValidator<LoginCommand>
{
    public LoginCommandValidator()
    {
        RuleFor(x => x.Email).ValidEmail();
        RuleFor(x => x.Password)
            .NotEmpty().WithMessage("Password is required.")
            .MaximumLength(128).WithMessage("Password must not exceed 128 characters.");
    }
}

internal sealed class LoginCommandHandler(
    UserManager<ApplicationUser> userManager,
    IdentityDbContext db,
    ITokenService tokenService,
    TimeProvider timeProvider) : IRequestHandler<LoginCommand, AuthSessionResult>
{
    public async Task<AuthSessionResult> Handle(LoginCommand request, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();

        string normalizedEmail = request.Email.Trim().ToLowerInvariant();
        ApplicationUser? user = await userManager.FindByEmailAsync(normalizedEmail);

        if (user is null)
        {
            throw new UnauthorizedException(
                IdentityErrorCodes.InvalidCredentials,
                "Invalid email or password.");
        }

        if (await userManager.IsLockedOutAsync(user))
        {
            (_, bool isLockedPortalAllowed) = await ResolvePortalAccessAsync(user, request.Portal);
            if (!isLockedPortalAllowed)
            {
                throw new UnauthorizedException(
                    IdentityErrorCodes.InvalidCredentials,
                    "Invalid email or password.");
            }

            throw new ForbiddenException(
                IdentityErrorCodes.AccountLocked,
                "Account is temporarily locked due to multiple failed login attempts. Please try again later.");
        }

        bool isPasswordValid = await userManager.CheckPasswordAsync(user, password: request.Password);
        if (!isPasswordValid)
        {
            await userManager.AccessFailedAsync(user);

            if (await userManager.IsLockedOutAsync(user))
            {
                (_, bool isFailedPortalAllowed) = await ResolvePortalAccessAsync(user, request.Portal);
                if (isFailedPortalAllowed)
                {
                    throw new ForbiddenException(
                        IdentityErrorCodes.AccountLocked,
                        "Account is temporarily locked due to multiple failed login attempts. Please try again later.");
                }
            }

            throw new UnauthorizedException(
                IdentityErrorCodes.InvalidCredentials,
                "Invalid email or password.");
        }

        (string primaryRole, bool isPortalAllowed) = await ResolvePortalAccessAsync(user, request.Portal);

        // Reject cross-portal logins with generic 401 to prevent account/role enumeration
        if (!isPortalAllowed)
        {
            throw new UnauthorizedException(
                IdentityErrorCodes.InvalidCredentials,
                "Invalid email or password.");
        }

        if (user.IsSuspended)
        {
            throw new ForbiddenException(
                IdentityErrorCodes.AccountSuspended,
                "Your account has been suspended. Please contact support.");
        }

        // Skip needless UPDATE when user already has zero failed attempts
        if (user.AccessFailedCount > 0 || user.LockoutEnd is not null)
        {
            await userManager.ResetAccessFailedCountAsync(user);
        }

        DateTimeOffset now = timeProvider.GetUtcNow();
        Guid familyId = Guid.CreateVersion7(now);
        (string accessToken, int expiresIn) = tokenService.GenerateAccessToken(user, primaryRole);
        string rawRefreshToken = tokenService.GenerateRefreshTokenRaw();
        DateTimeOffset refreshTokenExpiresAt = tokenService.GetRefreshTokenExpiresAt();

        db.RefreshTokens.Add(new RefreshToken
        {
            Id = Guid.CreateVersion7(now),
            UserId = user.Id,
            TokenHash = tokenService.HashRefreshToken(rawRefreshToken),
            FamilyId = familyId,
            CreatedAt = now,
            ExpiresAt = refreshTokenExpiresAt,
            IsRevoked = false
        });
        await db.SaveChangesAsync(ct);

        AuthUserDto userDto = IdentityMapper.ToAuthUserDto(user, primaryRole);
        return new AuthSessionResult(
            new AuthResponseDto(accessToken, expiresIn, userDto),
            rawRefreshToken,
            refreshTokenExpiresAt);
    }

    private async Task<(string PrimaryRole, bool IsPortalAllowed)> ResolvePortalAccessAsync(
        ApplicationUser user,
        LoginPortal portal)
    {
        IList<string> roles = await userManager.GetRolesAsync(user);
        string primaryRole = roles.FirstOrDefault() ?? IdentityRoles.User;
        string[] allowedRoles = portal == LoginPortal.Admin
            ? IdentityRoles.AdminPortalRoles
            : IdentityRoles.PublicPortalRoles;
        bool isPortalAllowed = allowedRoles.Contains(primaryRole, StringComparer.OrdinalIgnoreCase);

        return (primaryRole, isPortalAllowed);
    }
}
