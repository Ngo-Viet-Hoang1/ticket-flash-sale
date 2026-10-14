using MediatR;
using Microsoft.EntityFrameworkCore;
using TicketFlashSale.Modules.Identity.Data;
using TicketFlashSale.Modules.Identity.Services;

namespace TicketFlashSale.Modules.Identity.Features.Logout;

public sealed record LogoutCommand(string? RawRefreshToken) : IRequest;

internal sealed class LogoutCommandHandler(
    IdentityDbContext db,
    ITokenService tokenService,
    TimeProvider timeProvider) : IRequestHandler<LogoutCommand>
{
    public async Task Handle(LogoutCommand request, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.RawRefreshToken))
        {
            return;
        }

        DateTimeOffset now = timeProvider.GetUtcNow();
        string tokenHash = tokenService.HashRefreshToken(request.RawRefreshToken);

        await db.RefreshTokens
            .Where(t => t.TokenHash == tokenHash && !t.IsRevoked)
            .ExecuteUpdateAsync(s => s
                .SetProperty(t => t.IsRevoked, true)
                .SetProperty(t => t.RevokedAt, now)
                .SetProperty(t => t.RevokedReason, "Logout"), ct);
    }
}
