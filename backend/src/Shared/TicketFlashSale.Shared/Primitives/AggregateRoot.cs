namespace TicketFlashSale.Shared.Primitives;

public abstract class AggregateRoot<TId> : Entity<TId> where TId : notnull
{
    private readonly List<IIntegrationEvent> _events = [];

    public IReadOnlyCollection<IIntegrationEvent> DomainEvents => _events.AsReadOnly();

    protected void RaiseDomainEvent(IIntegrationEvent domainEvent) => _events.Add(domainEvent);

    public void ClearDomainEvents() => _events.Clear();
}
