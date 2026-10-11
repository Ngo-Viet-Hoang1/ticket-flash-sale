using Microsoft.AspNetCore.Identity;

namespace TicketFlashSale.Modules.Identity.Data.Entities;

internal sealed class ApplicationUser : IdentityUser<Guid>
{
    public string FullName { get; set; } = string.Empty;
    public bool IsSuspended { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset? UpdatedAt { get; set; }
}
