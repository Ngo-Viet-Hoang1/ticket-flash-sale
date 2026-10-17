namespace TicketFlashSale.Shared.Exceptions;

/// <summary>
/// Represents a temporary service unavailability failure mapped to HTTP 503 Service Unavailable.
/// </summary>
public class ServiceUnavailableException(string code, string message) : Exception(message)
{
    public string Code { get; } = code;

    public ServiceUnavailableException(string message = "The requested service is temporarily unavailable.")
        : this("SERVICE_UNAVAILABLE", message)
    {
    }
}
