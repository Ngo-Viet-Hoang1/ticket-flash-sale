using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Logging;
using TicketFlashSale.Modules.Identity.Data.Entities;
using TicketFlashSale.Modules.Identity.Features.Common;

namespace TicketFlashSale.Modules.Identity.Data;

internal sealed class IdentityDataSeeder(
    RoleManager<IdentityRole<Guid>> roleManager,
    UserManager<ApplicationUser> userManager,
    TimeProvider timeProvider,
    ILogger<IdentityDataSeeder> logger)
{
    public async Task SeedAsync(CancellationToken ct = default)
    {
        foreach (string roleName in IdentityRoles.All)
        {
            if (!await roleManager.RoleExistsAsync(roleName))
            {
                IdentityResult roleResult = await roleManager.CreateAsync(new IdentityRole<Guid>(roleName));
                if (!roleResult.Succeeded)
                {
                    logger.LogWarning("Failed to create role {Role}: {Errors}",
                        roleName, string.Join(", ", roleResult.Errors.Select(e => e.Description)));
                }
            }
        }

        await EnsureSeedUserAsync("fan.starsea@tfs.vn", "Chaotic Star Sea Supporter", "Pass@12345", IdentityRoles.User, ct);
        await EnsureSeedUserAsync("organizer@tfs.vn", "Event Organizer", "Pass@12345", IdentityRoles.Organizer, ct);
        await EnsureSeedUserAsync("admin@tfs.vn", "System Administrator", "Pass@12345", IdentityRoles.Admin, ct);
    }

    private async Task EnsureSeedUserAsync(
        string email,
        string fullName,
        string password,
        string role,
        CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();

        ApplicationUser? existing = await userManager.FindByEmailAsync(email);
        if (existing is not null)
        {
            if (!await userManager.IsInRoleAsync(existing, role))
            {
                await userManager.AddToRoleAsync(existing, role);
            }
            return;
        }

        DateTimeOffset now = timeProvider.GetUtcNow();
        ApplicationUser user = new()
        {
            Id = Guid.CreateVersion7(now),
            UserName = email,
            Email = email,
            FullName = fullName,
            EmailConfirmed = true,
            LockoutEnabled = true,
            CreatedAt = now
        };

        IdentityResult createResult = await userManager.CreateAsync(user, password);
        if (!createResult.Succeeded)
        {
            logger.LogWarning("Failed to seed development user {Email}: {Errors}",
                email, string.Join(", ", createResult.Errors.Select(e => e.Description)));
            return;
        }

        await userManager.AddToRoleAsync(user, role);
    }
}
