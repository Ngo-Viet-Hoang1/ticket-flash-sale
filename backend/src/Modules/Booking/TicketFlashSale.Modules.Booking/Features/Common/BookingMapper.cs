using Riok.Mapperly.Abstractions;
using TicketFlashSale.Modules.Booking.Contracts;
using TicketFlashSale.Modules.Booking.Data.Entities;

namespace TicketFlashSale.Modules.Booking.Features.Common;

[Mapper(RequiredMappingStrategy = RequiredMappingStrategy.Target)]
internal static partial class BookingMapper
{
    [MapProperty(nameof(Order.Id), nameof(OrderDetailsDto.OrderId))]
    internal static partial OrderDetailsDto ToOrderDetailsDto(
        Order order,
        DateTimeOffset serverTime);

    internal static partial OrderItemDto ToOrderItemDto(OrderItem item);
}
