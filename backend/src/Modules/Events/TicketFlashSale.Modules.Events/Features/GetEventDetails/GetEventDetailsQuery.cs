using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using TicketFlashSale.Modules.Events.Contracts;
using TicketFlashSale.Modules.Events.Data;
using TicketFlashSale.Modules.Events.Data.Entities;
using TicketFlashSale.Shared.Exceptions;

namespace TicketFlashSale.Modules.Events.Features.GetEventDetails;

public sealed record GetEventDetailsQuery(Guid Id) : IRequest<EventDetailsDto>;

internal sealed class GetEventDetailsQueryValidator : AbstractValidator<GetEventDetailsQuery>
{
    public GetEventDetailsQueryValidator()
    {
        RuleFor(x => x.Id)
            .NotEmpty()
            .WithMessage("Event ID is required.");
    }
}

internal sealed class GetEventDetailsQueryHandler(
    EventsDbContext db,
    TimeProvider timeProvider) : IRequestHandler<GetEventDetailsQuery, EventDetailsDto>
{
    public async Task<EventDetailsDto> Handle(GetEventDetailsQuery request, CancellationToken ct)
    {
        DateTimeOffset now = timeProvider.GetUtcNow();

        var eventData = await db.Events
            .AsNoTracking()
            .Where(e => e.Id == request.Id && e.Status != EventStatus.Draft)
            .Select(e => new
            {
                e.Id,
                e.Title,
                e.Description,
                e.BannerUrl,
                e.Status,
                e.Category,
                e.EventDate,
                e.SaleStartAt,
                e.SaleEndAt,
                e.VenueId,
                Currency = e.TicketTiers.Select(t => t.Currency).FirstOrDefault() ?? "USD",
                Venue = new VenueDetailsDto(
                    e.Venue.Id,
                    e.Venue.Name,
                    e.Venue.Address,
                    e.Venue.City,
                    e.Venue.TotalCapacity),
                TicketTiers = e.TicketTiers
                    .OrderBy(t => t.Price)
                    .Select(t => new TicketTierDetailsDto(t.Id, t.Name, t.Price, t.ColorCode))
                    .ToList()
            })
            .FirstOrDefaultAsync(ct);

        if (eventData is null)
        {
            throw new NotFoundException("Event.NotFound", $"Event with ID '{request.Id}' was not found.");
        }

        var sections = await db.Sections
            .AsNoTracking()
            .Where(s => s.VenueId == eventData.VenueId)
            .OrderBy(s => s.DisplayOrder)
            .Select(s => new SectionProjection(s.Id, s.Name, s.Capacity))
            .ToListAsync(ct);

        var seatStats = await db.EventSeats
            .AsNoTracking()
            .Where(es => es.EventId == request.Id)
            .GroupBy(es => new { es.SectionId, es.TicketTierId })
            .Select(g => new SeatStatProjection(
                g.Key.SectionId,
                g.Key.TicketTierId,
                g.Count(es =>
                    es.Status == EventSeatStatus.Available ||
                    (es.Status == EventSeatStatus.Held && es.HoldUntil <= now))))
            .ToListAsync(ct);

        EventStatus effectiveStatus = Event.ResolveEffectiveStatus(
            eventData.Status,
            now,
            eventData.SaleStartAt,
            eventData.SaleEndAt,
            eventData.EventDate);

        List<SectionOverviewDto> sectionDtos = BuildSectionOverviews(
            sections,
            seatStats,
            eventData.TicketTiers,
            effectiveStatus);

        return new EventDetailsDto(
            eventData.Id,
            eventData.Title,
            eventData.Description,
            eventData.BannerUrl,
            effectiveStatus,
            eventData.Category,
            eventData.EventDate,
            eventData.SaleStartAt,
            eventData.SaleEndAt,
            IsOnSale: effectiveStatus == EventStatus.OnSale,
            ServerTime: now,
            eventData.Currency,
            eventData.Venue,
            eventData.TicketTiers,
            sectionDtos);
    }

    private static List<SectionOverviewDto> BuildSectionOverviews(
        List<SectionProjection> sections,
        List<SeatStatProjection> seatStats,
        List<TicketTierDetailsDto> ticketTiers,
        EventStatus effectiveStatus)
    {
        Dictionary<Guid, decimal> tierPrices = ticketTiers.ToDictionary(t => t.Id, t => t.Price);

        var statsBySection = seatStats
            .GroupBy(s => s.SectionId)
            .ToDictionary(
                g => g.Key,
                g => (
                    AvailableSeats: g.Sum(x => x.AvailableSeats),
                    StartingPrice: g
                        .Where(x => tierPrices.ContainsKey(x.TicketTierId))
                        .Min(x => (decimal?)tierPrices[x.TicketTierId])
                ));

        List<SectionOverviewDto> result = new(sections.Count);

        foreach (SectionProjection sec in sections)
        {
            if (statsBySection.TryGetValue(sec.Id, out var stats))
            {
                result.Add(new SectionOverviewDto(sec.Id, sec.Name, stats.AvailableSeats, stats.StartingPrice));
            }
            else
            {
                int fallbackAvailable = effectiveStatus == EventStatus.Published ? sec.Capacity : 0;
                result.Add(new SectionOverviewDto(sec.Id, sec.Name, fallbackAvailable, StartingPrice: null));
            }
        }

        return result;
    }

    private sealed record SectionProjection(Guid Id, string Name, int Capacity);

    private sealed record SeatStatProjection(Guid SectionId, Guid TicketTierId, int AvailableSeats);
}
