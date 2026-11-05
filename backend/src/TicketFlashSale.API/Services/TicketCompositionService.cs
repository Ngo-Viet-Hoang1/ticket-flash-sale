using MediatR;
using TicketFlashSale.API.Contracts;
using TicketFlashSale.Modules.Booking.Contracts;
using TicketFlashSale.Modules.Booking.Features.GetMyTickets;
using TicketFlashSale.Modules.Booking.Features.GetTicketById;
using TicketFlashSale.Modules.Events.Contracts;
using TicketFlashSale.Modules.Events.Features.GetEventsBriefByIds;
using TicketFlashSale.Shared.Pagination;

namespace TicketFlashSale.API.Services;

public sealed class TicketCompositionService(ISender sender)
{
    public async Task<SliceResult<TicketSummaryResponse>> GetMyTicketsAsync(
        Guid userId,
        Guid? orderId,
        TicketStatus? status,
        int pageNumber,
        int pageSize,
        CancellationToken ct)
    {
        SliceResult<TicketSummaryDto> tickets = await sender.Send(
            new GetMyTicketsQuery(userId, orderId, status, pageNumber, pageSize), ct);

        if (tickets.Items.Count == 0)
        {
            return new SliceResult<TicketSummaryResponse>(
                [], tickets.PageNumber, tickets.PageSize, tickets.HasNextPage);
        }

        Guid[] eventIds = [.. tickets.Items.Select(t => t.EventId).Distinct()];
        IReadOnlyDictionary<Guid, EventBriefDto> events = await sender.Send(
            new GetEventsBriefByIdsQuery(eventIds), ct);

        List<TicketSummaryResponse> composed = new(tickets.Items.Count);
        foreach (TicketSummaryDto ticket in tickets.Items)
        {
            composed.Add(new TicketSummaryResponse(
                ticket.TicketId,
                ticket.EventId,
                ticket.TicketCode,
                ticket.Status,
                ticket.SectionName,
                ticket.RowLabel,
                ticket.SeatNumber,
                ticket.TierName,
                ticket.UnitPrice,
                ticket.Currency,
                events.GetValueOrDefault(ticket.EventId)));
        }

        return new SliceResult<TicketSummaryResponse>(
            composed, tickets.PageNumber, tickets.PageSize, tickets.HasNextPage);
    }

    public async Task<TicketDetailsResponse> GetTicketByIdAsync(
        Guid ticketId,
        Guid currentUserId,
        CancellationToken ct)
    {
        TicketDetailsDto ticket = await sender.Send(new GetTicketByIdQuery(ticketId, currentUserId), ct);

        IReadOnlyDictionary<Guid, EventBriefDto> events = await sender.Send(
            new GetEventsBriefByIdsQuery([ticket.EventId]), ct);

        return new TicketDetailsResponse(
            ticket.TicketId,
            ticket.EventId,
            ticket.TicketCode,
            ticket.Status,
            ticket.SectionName,
            ticket.RowLabel,
            ticket.SeatNumber,
            ticket.TierName,
            ticket.UnitPrice,
            ticket.Currency,
            ticket.QrPayload,
            events.GetValueOrDefault(ticket.EventId));
    }
}
