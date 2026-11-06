using Riok.Mapperly.Abstractions;
using TicketFlashSale.Modules.Payments.Contracts;
using TicketFlashSale.Modules.Payments.Data.Entities;

namespace TicketFlashSale.Modules.Payments.Features.Common;

[Mapper(RequiredMappingStrategy = RequiredMappingStrategy.Target)]
internal static partial class PaymentsMapper
{
    [MapProperty(nameof(PaymentTransaction.Id), nameof(PaymentRecordDto.PaymentId))]
    internal static partial PaymentRecordDto ToPaymentRecordDto(PaymentTransaction payment);
}
