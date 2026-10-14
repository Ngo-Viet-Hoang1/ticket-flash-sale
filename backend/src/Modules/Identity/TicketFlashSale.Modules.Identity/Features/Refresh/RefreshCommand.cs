using MediatR;
using Microsoft.EntityFrameworkCore;
using TicketFlashSale.Modules.Identity.Contracts;
using TicketFlashSale.Modules.Identity.Data;
using TicketFlashSale.Modules.Identity.Data.Entities;
using TicketFlashSale.Modules.Identity.Features.Common;
using TicketFlashSale.Modules.Identity.Services;
using TicketFlashSale.Shared.Exceptions;

namespace TicketFlashSale.Modules.Identity.Features.Refresh;

public sealed record RefreshCommand(string? RawRefreshToken) : IRequest<AuthSessionResult>;

internal sealed class RefreshCommandHandler(
    IdentityDbContext db,
    ITokenService tokenService,
    TimeProvider timeProvider) : IRequestHandler<RefreshCommand, AuthSessionResult>
{
    public async Task<AuthSessionResult> Handle(RefreshCommand request, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.RawRefreshToken))
        {
            throw new UnauthorizedException(
                IdentityErrorCodes.InvalidRefreshToken,
                "Refresh token is missing.");
        }

        DateTimeOffset now = timeProvider.GetUtcNow();
        string tokenHash = tokenService.HashRefreshToken(request.RawRefreshToken);
        string nextRawToken = tokenService.GenerateRefreshTokenRaw();
        string nextTokenHash = tokenService.HashRefreshToken(nextRawToken);
        DateTimeOffset nextExpiresAt = tokenService.GetRefreshTokenExpiresAt();

        // Atomic single-statement rotation ensures at most one concurrent caller claims the active token.
        int affected = await db.RefreshTokens
            .Where(t => t.TokenHash == tokenHash && !t.IsRevoked && t.ExpiresAt > now)
            .ExecuteUpdateAsync(s => s
                .SetProperty(t => t.IsRevoked, true)
                .SetProperty(t => t.RevokedAt, now)
                .SetProperty(t => t.RevokedReason, "Rotated")
                .SetProperty(t => t.ReplacedByTokenHash, nextTokenHash), ct);

        if (affected == 0)
        {
            RefreshTokenLookup? existing = await db.RefreshTokens
                .AsNoTracking()
                .Where(t => t.TokenHash == tokenHash)
                .Select(t => new RefreshTokenLookup(t.FamilyId, t.IsRevoked, t.ExpiresAt))
                .FirstOrDefaultAsync(ct);

            if (existing is null || !existing.IsRevoked || existing.ExpiresAt <= now)
            {
                throw new UnauthorizedException(
                    IdentityErrorCodes.InvalidRefreshToken,
                    "Refresh token is invalid or expired.");
            }

            // NOTE (Scaling / Multi-Tab Tradeoff):
            // Any replay of an already-revoked token immediately revokes the whole session family.
            // If multi-tab refresh races occur later in production, introduce a short grace window
            // (e.g. 3-5s on RevokedReason == "Rotated") paired with Web Locks on the client.
            await db.RefreshTokens
                .Where(t => t.FamilyId == existing.FamilyId && !t.IsRevoked)
                .ExecuteUpdateAsync(s => s
                    .SetProperty(t => t.IsRevoked, true)
                    .SetProperty(t => t.RevokedAt, now)
                    .SetProperty(t => t.RevokedReason, "ReuseDetected"), ct);

            throw new UnauthorizedException(
                IdentityErrorCodes.RefreshTokenReused,
                "Refresh token reuse detected. Session family has been revoked.");
        }

        SessionUserRow? sessionUser = await (
            from token in db.RefreshTokens.AsNoTracking()
            where token.TokenHash == tokenHash
            join user in db.Users.AsNoTracking() on token.UserId equals user.Id
            join userRole in db.UserRoles.AsNoTracking() on user.Id equals userRole.UserId into userRoles
            from userRole in userRoles.DefaultIfEmpty()
            join role in db.Roles.AsNoTracking() on userRole.RoleId equals role.Id into roles
            from role in roles.DefaultIfEmpty()
            select new SessionUserRow(
                token.FamilyId,
                user,
                role != null ? role.Name : null))
            .FirstOrDefaultAsync(ct);

        if (sessionUser is null)
        {
            throw new UnauthorizedException(
                IdentityErrorCodes.InvalidRefreshToken,
                "User associated with refresh token no longer exists.");
        }

        if (sessionUser.User.IsSuspended)
        {
            await db.RefreshTokens
                .Where(t => t.FamilyId == sessionUser.FamilyId && !t.IsRevoked)
                .ExecuteUpdateAsync(s => s
                    .SetProperty(t => t.IsRevoked, true)
                    .SetProperty(t => t.RevokedAt, now)
                    .SetProperty(t => t.RevokedReason, "AdminSuspended"), ct);

            throw new ForbiddenException(
                IdentityErrorCodes.AccountSuspended,
                "Your account has been suspended.");
        }

        string primaryRole = sessionUser.RoleName ?? IdentityRoles.User;

        RefreshToken successorToken = new()
        {
            Id = Guid.CreateVersion7(now),
            UserId = sessionUser.User.Id,
            TokenHash = nextTokenHash,
            FamilyId = sessionUser.FamilyId,
            CreatedAt = now,
            ExpiresAt = nextExpiresAt,
            IsRevoked = false
        };

        db.RefreshTokens.Add(successorToken);
        await db.SaveChangesAsync(ct);

        (string accessToken, int expiresIn) = tokenService.GenerateAccessToken(sessionUser.User, primaryRole);
        AuthUserDto userDto = IdentityMapper.ToAuthUserDto(sessionUser.User, primaryRole);

        return new AuthSessionResult(
            new AuthResponseDto(accessToken, expiresIn, userDto),
            nextRawToken,
            nextExpiresAt);
    }

    private sealed record RefreshTokenLookup(Guid FamilyId, bool IsRevoked, DateTimeOffset ExpiresAt);

    private sealed record SessionUserRow(Guid FamilyId, ApplicationUser User, string? RoleName);
}
