using MediatR;
using TicketFlashSale.API.Contracts;
using TicketFlashSale.Modules.Booking.Contracts;
using TicketFlashSale.Modules.Booking.Features.GetMyOrders;
using TicketFlashSale.Modules.Booking.Features.GetOrderById;
using TicketFlashSale.Modules.Events.Contracts;
using TicketFlashSale.Modules.Events.Features.GetEventsBriefByIds;
using TicketFlashSale.Shared.Pagination;

namespace TicketFlashSale.API.Services;

public sealed class OrderCompositionService(ISender sender)
{
    public async Task<OrderDetailsResponse> GetOrderByIdAsync(
        Guid orderId,
        Guid currentUserId,
        CancellationToken ct)
    {
        OrderDetailsDto order = await sender.Send(new GetOrderByIdQuery(orderId, currentUserId), ct);

        IReadOnlyDictionary<Guid, EventBriefDto> events = await sender.Send(
            new GetEventsBriefByIdsQuery([order.EventId]), ct);

        events.TryGetValue(order.EventId, out EventBriefDto? brief);

        return new OrderDetailsResponse(
            order.OrderId,
            order.EventId,
            order.Status,
            order.TotalAmount,
            order.Currency,
            order.ExpiresAt,
            order.ServerTime,
            order.CreatedAt,
            order.Items,
            brief?.Title,
            brief?.EventDate,
            brief?.VenueName);
    }

    public async Task<SliceResult<OrderSummaryResponse>> GetMyOrdersAsync(
        Guid userId,
        OrderStatus? status,
        int pageNumber,
        int pageSize,
        CancellationToken ct)
    {
        SliceResult<OrderSummaryDto> orders = await sender.Send(
            new GetMyOrdersQuery(userId, status, pageNumber, pageSize), ct);

        if (orders.Items.Count == 0)
        {
            return new SliceResult<OrderSummaryResponse>(
                [], orders.PageNumber, orders.PageSize, orders.HasNextPage);
        }

        Guid[] eventIds = [.. orders.Items.Select(o => o.EventId).Distinct()];
        IReadOnlyDictionary<Guid, EventBriefDto> events = await sender.Send(
            new GetEventsBriefByIdsQuery(eventIds), ct);

        List<OrderSummaryResponse> composed = new(orders.Items.Count);
        foreach (OrderSummaryDto order in orders.Items)
        {
            events.TryGetValue(order.EventId, out EventBriefDto? brief);
            composed.Add(new OrderSummaryResponse(
                order.OrderId,
                order.EventId,
                order.Status,
                order.TotalAmount,
                order.Currency,
                order.SeatCount,
                order.ExpiresAt,
                order.CreatedAt,
                brief?.Title,
                brief?.EventDate,
                brief?.VenueName));
        }

        return new SliceResult<OrderSummaryResponse>(
            composed, orders.PageNumber, orders.PageSize, orders.HasNextPage);
    }
}
