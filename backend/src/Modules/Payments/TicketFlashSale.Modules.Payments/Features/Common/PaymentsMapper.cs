using Riok.Mapperly.Abstractions;
using TicketFlashSale.Modules.Payments.Contracts;
using TicketFlashSale.Modules.Payments.Data.Entities;

namespace TicketFlashSale.Modules.Payments.Features.Common;

[Mapper(RequiredMappingStrategy = RequiredMappingStrategy.Target)]
internal static partial class PaymentsMapper
{
    [MapProperty(nameof(PaymentTransaction.Id), nameof(PaymentTransactionSummaryDto.PaymentId))]
    internal static partial PaymentTransactionSummaryDto ToPaymentSummaryDto(PaymentTransaction payment);

    [MapProperty(nameof(Refund.Id), nameof(RefundDto.RefundId))]
    [MapProperty(nameof(Refund.PaymentTransactionId), nameof(RefundDto.PaymentId))]
    internal static partial RefundDto ToRefundDto(Refund refund);
}
