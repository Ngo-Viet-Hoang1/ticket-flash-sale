using FluentValidation;
using MediatR;
using Microsoft.AspNetCore.Identity;
using TicketFlashSale.Modules.Identity.Contracts;
using TicketFlashSale.Modules.Identity.Data;
using TicketFlashSale.Modules.Identity.Data.Entities;
using TicketFlashSale.Modules.Identity.Features.Common;
using TicketFlashSale.Modules.Identity.Services;
using TicketFlashSale.Shared.Exceptions;

namespace TicketFlashSale.Modules.Identity.Features.GoogleLogin;

public sealed record GoogleLoginCommand(string IdToken) : IRequest<AuthSessionResult>;

internal sealed class GoogleLoginCommandValidator : AbstractValidator<GoogleLoginCommand>
{
    public GoogleLoginCommandValidator()
    {
        RuleFor(x => x.IdToken)
            .NotEmpty().WithMessage("Google ID token is required.");
    }
}

internal sealed class GoogleLoginCommandHandler(
    IGoogleTokenValidator googleTokenValidator,
    UserManager<ApplicationUser> userManager,
    IdentityDbContext db,
    ITokenService tokenService,
    TimeProvider timeProvider) : IRequestHandler<GoogleLoginCommand, AuthSessionResult>
{
    public async Task<AuthSessionResult> Handle(GoogleLoginCommand request, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();

        GoogleUserPayload payload = await googleTokenValidator.ValidateAsync(request.IdToken, ct);

        if (!payload.EmailVerified)
        {
            throw new UnauthorizedException(
                IdentityErrorCodes.GoogleUnverifiedEmail,
                "The Google account email is not verified. Please verify your email with Google first.");
        }

        string normalizedEmail = payload.Email.Trim().ToLowerInvariant();

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        try
        {
            ApplicationUser? user = await userManager.FindByLoginAsync(
                IdentityProviders.Google, payload.Subject);

            string primaryRole = IdentityRoles.User;

            if (user is null)
            {
                user = await userManager.FindByEmailAsync(normalizedEmail);

                if (user is not null)
                {
                    IdentityResult linkResult = await userManager.AddLoginAsync(
                        user,
                        new UserLoginInfo(IdentityProviders.Google, payload.Subject, "Google"));

                    if (!linkResult.Succeeded)
                    {
                        string description = linkResult.Errors.FirstOrDefault()?.Description
                            ?? "Failed to link Google account.";
                        throw new ConflictException(IdentityErrorCodes.RegistrationFailed, description);
                    }
                }
                else
                {
                    DateTimeOffset createdTime = timeProvider.GetUtcNow();
                    user = new ApplicationUser
                    {
                        Id = Guid.CreateVersion7(createdTime),
                        Email = normalizedEmail,
                        UserName = normalizedEmail,
                        FullName = string.IsNullOrWhiteSpace(payload.Name) ? normalizedEmail : payload.Name.Trim(),
                        EmailConfirmed = true,
                        CreatedAt = createdTime
                    };

                    IdentityResult createResult = await userManager.CreateAsync(user);
                    if (!createResult.Succeeded)
                    {
                        string description = createResult.Errors.FirstOrDefault()?.Description
                            ?? "Failed to create user account.";
                        throw new ConflictException(IdentityErrorCodes.RegistrationFailed, description);
                    }

                    IdentityResult roleResult = await userManager.AddToRoleAsync(user, IdentityRoles.User);
                    if (!roleResult.Succeeded)
                    {
                        string description = roleResult.Errors.FirstOrDefault()?.Description
                            ?? "Failed to assign default user role.";
                        throw new ConflictException(IdentityErrorCodes.RegistrationFailed, description);
                    }

                    IdentityResult linkResult = await userManager.AddLoginAsync(
                        user,
                        new UserLoginInfo(IdentityProviders.Google, payload.Subject, "Google"));

                    if (!linkResult.Succeeded)
                    {
                        string description = linkResult.Errors.FirstOrDefault()?.Description
                            ?? "Failed to link Google account.";
                        throw new ConflictException(IdentityErrorCodes.RegistrationFailed, description);
                    }
                }
            }

            if (user.IsSuspended)
            {
                throw new ForbiddenException(
                    IdentityErrorCodes.AccountSuspended,
                    "Your account has been suspended. Please contact support.");
            }

            IList<string> roles = await userManager.GetRolesAsync(user);
            primaryRole = roles.FirstOrDefault() ?? IdentityRoles.User;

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

            await tx.CommitAsync(ct);

            AuthUserDto userDto = IdentityMapper.ToAuthUserDto(user, primaryRole);
            return new AuthSessionResult(
                new AuthResponseDto(accessToken, expiresIn, userDto),
                rawRefreshToken,
                refreshTokenExpiresAt);
        }
        catch
        {
            await tx.RollbackAsync(ct);
            throw;
        }
    }
}
