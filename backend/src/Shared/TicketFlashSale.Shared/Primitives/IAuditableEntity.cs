namespace TicketFlashSale.Shared.Primitives;

public interface IAuditableEntity
{
    DateTimeOffset CreatedAt { get; }
    DateTimeOffset? UpdatedAt { get; }
    void SetCreatedAt(DateTimeOffset createdAt);
    void SetUpdatedAt(DateTimeOffset updatedAt);
}
