namespace TicketFlashSale.Shared.Contracts;

public interface IExecutionContextAccessor
{
    Guid UserId { get; }
    bool IsAuthenticated { get; }
}
