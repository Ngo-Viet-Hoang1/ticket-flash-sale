using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using TicketFlashSale.Modules.Booking.Contracts;
using TicketFlashSale.Modules.Booking.Data;

namespace TicketFlashSale.Modules.Booking.Features.GetEventSectionAvailability;

public sealed record GetEventSectionAvailabilityQuery(Guid EventId)
    : IRequest<IReadOnlyList<SectionAvailabilityDto>>;

internal sealed class GetEventSectionAvailabilityQueryValidator
    : AbstractValidator<GetEventSectionAvailabilityQuery>
{
    public GetEventSectionAvailabilityQueryValidator()
    {
        RuleFor(x => x.EventId)
            .NotEmpty()
            .WithMessage("Event ID is required.");
    }
}

internal sealed class GetEventSectionAvailabilityQueryHandler(
    BookingDbContext db,
    TimeProvider timeProvider)
    : IRequestHandler<GetEventSectionAvailabilityQuery, IReadOnlyList<SectionAvailabilityDto>>
{
    public async Task<IReadOnlyList<SectionAvailabilityDto>> Handle(
        GetEventSectionAvailabilityQuery request,
        CancellationToken ct)
    {
        DateTimeOffset now = timeProvider.GetUtcNow();

        return await db.EventSeats
            .AsNoTracking()
            .Where(es => es.EventId == request.EventId)
            .GroupBy(es => es.SectionId)
            .Select(g => new SectionAvailabilityDto(
                g.Key,
                g.Count(es =>
                    es.Status == EventSeatStatus.Available ||
                    (es.Status == EventSeatStatus.Held && es.HeldUntil <= now)),
                g.Min(es => (decimal?)es.UnitPrice)))
            .ToListAsync(ct);
    }
}
