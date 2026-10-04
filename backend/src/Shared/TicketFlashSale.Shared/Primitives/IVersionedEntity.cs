namespace TicketFlashSale.Shared.Primitives;

public interface IVersionedEntity
{
    uint Version { get; }
}
