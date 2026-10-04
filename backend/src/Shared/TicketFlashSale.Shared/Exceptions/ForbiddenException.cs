namespace TicketFlashSale.Shared.Exceptions;

public class ForbiddenException(string code, string message) : Exception(message)
{
    public string Code { get; } = code;

    public ForbiddenException(string message = "You do not have permission to access this resource.")
        : this("FORBIDDEN", message)
    {
    }
}
