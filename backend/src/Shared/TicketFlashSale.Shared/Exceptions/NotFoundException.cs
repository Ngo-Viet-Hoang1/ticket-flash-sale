namespace TicketFlashSale.Shared.Exceptions;

public class NotFoundException(string code, string message) : Exception(message)
{
    public string Code { get; } = code;

    public NotFoundException(string message) : this("NOT_FOUND", message)
    {
    }
}
