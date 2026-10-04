namespace TicketFlashSale.Shared.Exceptions;

public class ConflictException(string code, string message) : Exception(message)
{
    public string Code { get; } = code;

    public ConflictException(string message) : this("CONFLICT", message)
    {
    }
}
