namespace TicketFlashSale.Shared.Primitives;

/// <summary>
/// Value Object base record utilizing C# native structural equality (zero-boxing, zero-reflection).
/// Inherit from this record to define immutable domain value objects.
/// </summary>
public abstract record ValueObject;
