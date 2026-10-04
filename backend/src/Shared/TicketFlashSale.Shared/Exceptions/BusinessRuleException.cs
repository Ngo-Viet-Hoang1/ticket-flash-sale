namespace TicketFlashSale.Shared.Exceptions;

public class BusinessRuleException(string code, string message) : Exception(message)
{
    public string Code { get; } = code;

    public BusinessRuleException(string message) : this("BUSINESS_RULE_VIOLATION", message)
    {
    }
}
