using MediatR;
using Microsoft.EntityFrameworkCore;
using TicketFlashSale.Modules.Booking.Contracts;
using TicketFlashSale.Modules.Booking.Data;
using TicketFlashSale.Modules.Booking.Data.Entities;
using TicketFlashSale.Shared.Pagination;

namespace TicketFlashSale.Modules.Booking.Features.GetMyTickets;

public sealed record GetMyTicketsQuery(
    Guid UserId,
    Guid? OrderId = null,
    TicketStatus? Status = null,
    int PageNumber = 1,
    int PageSize = 20) : IRequest<SliceResult<TicketSummaryDto>>;

internal sealed class GetMyTicketsQueryHandler(BookingDbContext db)
    : IRequestHandler<GetMyTicketsQuery, SliceResult<TicketSummaryDto>>
{
    public async Task<SliceResult<TicketSummaryDto>> Handle(GetMyTicketsQuery request, CancellationToken ct)
    {
        IQueryable<Ticket> query = db.Tickets
            .AsNoTracking()
            .Where(t => t.UserId == request.UserId);

        if (request.OrderId.HasValue)
        {
            query = query.Where(t => t.OrderId == request.OrderId.Value);
        }

        if (request.Status.HasValue)
        {
            query = query.Where(t => t.Status == request.Status.Value);
        }

        return await query
            .OrderByDescending(t => t.CreatedAt)
            .ThenByDescending(t => t.Id)
            .Select(t => new TicketSummaryDto(
                t.Id,
                t.EventId,
                t.TicketCode,
                t.Status,
                t.EventSeat.SectionName,
                t.EventSeat.RowLabel,
                t.EventSeat.SeatNumber,
                t.EventSeat.TierName,
                t.EventSeat.UnitPrice,
                t.Order.Currency))
            .ToSliceResultAsync(request.PageNumber, request.PageSize, ct);
    }
}
