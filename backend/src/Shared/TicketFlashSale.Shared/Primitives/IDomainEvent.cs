using MediatR;

namespace TicketFlashSale.Shared.Primitives;

/// <summary>
/// Marker interface representing an in-process domain event dispatched via MediatR within a module boundary.
/// </summary>
public interface IDomainEvent : INotification;
