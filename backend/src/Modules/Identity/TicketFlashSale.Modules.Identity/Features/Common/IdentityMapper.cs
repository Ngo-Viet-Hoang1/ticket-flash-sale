using Riok.Mapperly.Abstractions;
using TicketFlashSale.Modules.Identity.Contracts;
using TicketFlashSale.Modules.Identity.Data.Entities;

namespace TicketFlashSale.Modules.Identity.Features.Common;

[Mapper(RequiredMappingStrategy = RequiredMappingStrategy.Target)]
internal static partial class IdentityMapper
{
    [MapProperty(nameof(ApplicationUser.Email), nameof(AuthUserDto.Email), Use = nameof(MapEmailOrEmpty))]
    internal static partial AuthUserDto ToAuthUserDto(ApplicationUser user, string role);

    private static string MapEmailOrEmpty(string? email) => email ?? string.Empty;
}
