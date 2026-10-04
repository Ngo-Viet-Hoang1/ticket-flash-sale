namespace TicketFlashSale.Shared.Exceptions;

public class ValidationException(IReadOnlyDictionary<string, string[]> errors)
    : Exception("One or more validation failures occurred.")
{
    public string Code { get; } = "VALIDATION_FAILED";
    public IReadOnlyDictionary<string, string[]> Errors { get; } = errors;
}
