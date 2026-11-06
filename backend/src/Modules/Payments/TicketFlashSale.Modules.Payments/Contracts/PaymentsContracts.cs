namespace TicketFlashSale.Modules.Payments.Contracts;

public enum PaymentStatus
{
    Succeeded = 0,
    Failed = 1
}

public sealed record PayOrderRequest(
    PaymentStatus Outcome = PaymentStatus.Succeeded,
    string? FailureReason = null);

public sealed record PaymentRecordDto(
    Guid PaymentId,
    PaymentStatus Status,
    string? FailureReason);
