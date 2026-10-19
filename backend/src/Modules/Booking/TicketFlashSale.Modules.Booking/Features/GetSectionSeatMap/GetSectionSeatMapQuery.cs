using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using TicketFlashSale.Modules.Booking.Contracts;
using TicketFlashSale.Modules.Booking.Data;

namespace TicketFlashSale.Modules.Booking.Features.GetSectionSeatMap;

public sealed record GetSectionSeatMapQuery(Guid EventId, Guid SectionId)
    : IRequest<IReadOnlyList<SeatItemDto>>;

internal sealed class GetSectionSeatMapQueryValidator
    : AbstractValidator<GetSectionSeatMapQuery>
{
    public GetSectionSeatMapQueryValidator()
    {
        RuleFor(x => x.EventId)
            .NotEmpty()
            .WithMessage("Event ID is required.");

        RuleFor(x => x.SectionId)
            .NotEmpty()
            .WithMessage("Section ID is required.");
    }
}

internal sealed class GetSectionSeatMapQueryHandler(
    BookingDbContext db,
    TimeProvider timeProvider)
    : IRequestHandler<GetSectionSeatMapQuery, IReadOnlyList<SeatItemDto>>
{
    public async Task<IReadOnlyList<SeatItemDto>> Handle(
        GetSectionSeatMapQuery request,
        CancellationToken ct)
    {
        DateTimeOffset now = timeProvider.GetUtcNow();

        return await db.EventSeats
            .AsNoTracking()
            .Where(es => es.EventId == request.EventId && es.SectionId == request.SectionId)
            .OrderBy(es => es.RowLabel)
            .ThenBy(es => es.SeatNumber)
            .Select(es => new SeatItemDto(
                es.Id,
                es.RowLabel,
                es.SeatNumber,
                es.UnitPrice,
                es.Status == EventSeatStatus.Available || (es.Status == EventSeatStatus.Held && es.HeldUntil <= now)
                    ? EventSeatStatus.Available
                    : es.Status))
            .ToListAsync(ct);
    }
}
