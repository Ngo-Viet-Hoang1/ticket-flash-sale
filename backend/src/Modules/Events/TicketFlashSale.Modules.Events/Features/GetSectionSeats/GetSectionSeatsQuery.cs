using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using TicketFlashSale.Modules.Events.Contracts;
using TicketFlashSale.Modules.Events.Data;
using TicketFlashSale.Shared.Exceptions;

namespace TicketFlashSale.Modules.Events.Features.GetSectionSeats;

public sealed record GetSectionSeatsQuery(Guid EventId, Guid SectionId) : IRequest<SectionSeatMapDto>;

internal sealed class GetSectionSeatsQueryValidator : AbstractValidator<GetSectionSeatsQuery>
{
    public GetSectionSeatsQueryValidator()
    {
        RuleFor(x => x.EventId)
            .NotEmpty()
            .WithMessage("Event ID is required.");

        RuleFor(x => x.SectionId)
            .NotEmpty()
            .WithMessage("Section ID is required.");
    }
}

internal sealed class GetSectionSeatsQueryHandler(
    EventsDbContext db,
    TimeProvider timeProvider) : IRequestHandler<GetSectionSeatsQuery, SectionSeatMapDto>
{
    public async Task<SectionSeatMapDto> Handle(GetSectionSeatsQuery request, CancellationToken ct)
    {
        DateTimeOffset now = timeProvider.GetUtcNow();

        var sectionInfo = await (
            from e in db.Events.AsNoTracking()
            join s in db.Sections.AsNoTracking() on e.VenueId equals s.VenueId
            where e.Id == request.EventId && e.Status != EventStatus.Draft && s.Id == request.SectionId
            select new { s.Id, s.Name })
            .FirstOrDefaultAsync(ct);

        if (sectionInfo is null)
        {
            throw new NotFoundException(
                "Section.NotFound",
                $"Section '{request.SectionId}' was not found for event '{request.EventId}'.");
        }

        var seats = await db.EventSeats
            .AsNoTracking()
            .Where(es => es.EventId == request.EventId && es.SectionId == request.SectionId)
            .OrderBy(es => es.Seat.RowLabel)
            .ThenBy(es => es.Seat.SeatNumber)
            .Select(es => new SeatItemDto(
                es.Id,
                es.Seat.RowLabel,
                es.Seat.SeatNumber,
                es.TicketTier.Price,
                es.Status == EventSeatStatus.Available || (es.Status == EventSeatStatus.Held && es.HoldUntil <= now)
                    ? EventSeatStatus.Available
                    : es.Status
            ))
            .ToListAsync(ct);

        return new SectionSeatMapDto(
            sectionInfo.Id,
            sectionInfo.Name,
            seats);
    }
}
