using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.ValueGeneration;

namespace TicketFlashSale.Shared.Persistence.ValueGenerators;

/// <summary>
/// Generates time-ordered RFC 9562 UUIDv7 primary keys to avoid PostgreSQL B-tree index fragmentation.
/// </summary>
public sealed class GuidV7ValueGenerator : ValueGenerator<Guid>
{
    public override bool GeneratesTemporaryValues => false;

    public override Guid Next(EntityEntry entry) => Guid.CreateVersion7();
}
