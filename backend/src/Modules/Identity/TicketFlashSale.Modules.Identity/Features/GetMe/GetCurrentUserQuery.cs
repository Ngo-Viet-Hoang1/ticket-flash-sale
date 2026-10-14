using MediatR;
using Microsoft.EntityFrameworkCore;
using TicketFlashSale.Modules.Identity.Contracts;
using TicketFlashSale.Modules.Identity.Data;
using TicketFlashSale.Modules.Identity.Features.Common;
using TicketFlashSale.Shared.Exceptions;

namespace TicketFlashSale.Modules.Identity.Features.GetMe;

public sealed record GetCurrentUserQuery(Guid UserId) : IRequest<AuthUserDto>;

internal sealed class GetCurrentUserQueryHandler(IdentityDbContext db)
    : IRequestHandler<GetCurrentUserQuery, AuthUserDto>
{
    public async Task<AuthUserDto> Handle(GetCurrentUserQuery request, CancellationToken ct)
    {
        if (request.UserId == Guid.Empty)
        {
            throw new UnauthorizedException(
                IdentityErrorCodes.InvalidCredentials,
                "Authenticated user context is missing.");
        }

        UserProfileRow? userProfile = await (
            from user in db.Users.AsNoTracking()
            where user.Id == request.UserId
            join userRole in db.UserRoles.AsNoTracking() on user.Id equals userRole.UserId into userRoles
            from userRole in userRoles.DefaultIfEmpty()
            join role in db.Roles.AsNoTracking() on userRole.RoleId equals role.Id into roles
            from role in roles.DefaultIfEmpty()
            select new UserProfileRow(
                user.Id,
                user.Email ?? string.Empty,
                user.FullName,
                user.IsSuspended,
                role != null ? role.Name : null))
            .FirstOrDefaultAsync(ct);

        if (userProfile is null)
        {
            throw new NotFoundException(IdentityErrorCodes.UserNotFound, "User not found.");
        }

        if (userProfile.IsSuspended)
        {
            throw new ForbiddenException(
                IdentityErrorCodes.AccountSuspended,
                "Your account has been suspended.");
        }

        return new AuthUserDto(
            userProfile.Id,
            userProfile.Email,
            userProfile.FullName,
            userProfile.RoleName ?? IdentityRoles.User);
    }

    private sealed record UserProfileRow(
        Guid Id,
        string Email,
        string FullName,
        bool IsSuspended,
        string? RoleName);
}
