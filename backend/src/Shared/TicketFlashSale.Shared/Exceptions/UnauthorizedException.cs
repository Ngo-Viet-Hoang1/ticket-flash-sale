namespace TicketFlashSale.Shared.Exceptions;

/// <summary>
/// Represents an authentication failure mapped to HTTP 401 Unauthorized.
/// </summary>
public class UnauthorizedException(string code, string message) : Exception(message)
{
    public string Code { get; } = code;

    public UnauthorizedException(string message = "Authentication is required or credentials are invalid.")
        : this("UNAUTHORIZED", message)
    {
    }
}
