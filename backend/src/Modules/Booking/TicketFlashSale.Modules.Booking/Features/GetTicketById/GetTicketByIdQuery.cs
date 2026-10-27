using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using TicketFlashSale.Modules.Booking.Contracts;
using TicketFlashSale.Modules.Booking.Data;
using TicketFlashSale.Shared.Exceptions;

namespace TicketFlashSale.Modules.Booking.Features.GetTicketById;

public sealed record GetTicketByIdQuery(Guid TicketId, Guid CurrentUserId) : IRequest<TicketDetailsDto>;

internal sealed class GetTicketByIdQueryValidator : AbstractValidator<GetTicketByIdQuery>
{
    public GetTicketByIdQueryValidator()
    {
        RuleFor(x => x.TicketId).NotEmpty().WithMessage("Ticket ID is required.");
        RuleFor(x => x.CurrentUserId).NotEmpty().WithMessage("User ID is required.");
    }
}

internal sealed class GetTicketByIdQueryHandler(BookingDbContext db)
    : IRequestHandler<GetTicketByIdQuery, TicketDetailsDto>
{
    public async Task<TicketDetailsDto> Handle(GetTicketByIdQuery request, CancellationToken ct)
    {
        var ticket = await db.Tickets
            .AsNoTracking()
            .Where(t => t.Id == request.TicketId)
            .Select(t => new
            {
                t.Id,
                t.OrderId,
                t.EventId,
                t.UserId,
                t.TicketCode,
                t.Status,
                t.EventSeat.SectionName,
                t.EventSeat.RowLabel,
                t.EventSeat.SeatNumber,
                t.EventSeat.TierName,
                t.EventSeat.UnitPrice,
                t.Order.Currency,
                t.CreatedAt,
                t.QrPayload,
                t.CheckedInAt
            })
            .FirstOrDefaultAsync(ct);

        if (ticket is null)
        {
            throw new NotFoundException("Ticket.NotFound", $"Ticket '{request.TicketId}' was not found.");
        }

        if (ticket.UserId != request.CurrentUserId)
        {
            throw new ForbiddenException("Ticket.Forbidden", "You do not have permission to access this ticket.");
        }

        return new TicketDetailsDto(
            ticket.Id,
            ticket.OrderId,
            ticket.EventId,
            ticket.TicketCode,
            ticket.Status,
            ticket.SectionName,
            $"{ticket.RowLabel}{ticket.SeatNumber}",
            ticket.TierName,
            ticket.UnitPrice,
            ticket.Currency,
            ticket.CreatedAt,
            ticket.RowLabel,
            ticket.SeatNumber,
            ticket.QrPayload,
            ticket.CheckedInAt);
    }
}
