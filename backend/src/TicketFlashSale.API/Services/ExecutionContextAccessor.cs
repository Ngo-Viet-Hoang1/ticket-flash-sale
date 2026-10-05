using System.Security.Claims;
using TicketFlashSale.Shared.Contracts;

namespace TicketFlashSale.API.Services;

/// <summary>
/// Provides access to the currently authenticated user's context from HTTP claims.
/// </summary>
public sealed class ExecutionContextAccessor(IHttpContextAccessor httpContextAccessor) : IExecutionContextAccessor
{
    public bool IsAuthenticated => httpContextAccessor.HttpContext?.User.Identity?.IsAuthenticated ?? false;

    public Guid UserId
    {
        get
        {
            if (!IsAuthenticated)
            {
                return Guid.Empty;
            }

            var user = httpContextAccessor.HttpContext?.User;
            var userIdClaim = user?.FindFirst(ClaimTypes.NameIdentifier)?.Value
                ?? user?.FindFirst("sub")?.Value;

            return Guid.TryParse(userIdClaim, out var userId) ? userId : Guid.Empty;
        }
    }
}
