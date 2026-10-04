namespace TicketFlashSale.Shared.Primitives;

public interface IEntity;

public interface IEntity<out TId> : IEntity where TId : notnull
{
    TId Id { get; }
}
