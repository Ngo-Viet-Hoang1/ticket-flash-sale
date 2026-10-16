namespace TicketFlashSale.Shared.Primitives;

/// <summary>
/// Base class for all domain entities, providing primary key identification and audit timestamps.
/// </summary>
public abstract class Entity<TId> : IEntity<TId>, IAuditableEntity where TId : notnull
{
    public TId Id { get; protected set; } = default!;
    public DateTimeOffset CreatedAt { get; protected set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset? UpdatedAt { get; protected set; }

    public void SetCreatedAt(DateTimeOffset createdAt) => CreatedAt = createdAt;
    public void SetUpdatedAt(DateTimeOffset updatedAt) => UpdatedAt = updatedAt;
}
