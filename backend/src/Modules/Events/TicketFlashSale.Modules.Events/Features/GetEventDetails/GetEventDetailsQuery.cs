using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using TicketFlashSale.Modules.Events.Contracts;
using TicketFlashSale.Modules.Events.Data;
using TicketFlashSale.Modules.Events.Data.Entities;
using TicketFlashSale.Shared.Exceptions;

namespace TicketFlashSale.Modules.Events.Features.GetEventDetails;

public sealed record GetEventDetailsQuery(Guid Id) : IRequest<EventCatalogDetailsDto>;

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
    TimeProvider timeProvider) : IRequestHandler<GetEventDetailsQuery, EventCatalogDetailsDto>
{
    public async Task<EventCatalogDetailsDto> Handle(GetEventDetailsQuery request, CancellationToken ct)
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

        List<SectionCatalogDto> sections = await db.Sections
            .AsNoTracking()
            .Where(s => s.VenueId == eventData.VenueId)
            .OrderBy(s => s.DisplayOrder)
            .Select(s => new SectionCatalogDto(s.Id, s.Name, s.Capacity))
            .ToListAsync(ct);

        EventStatus effectiveStatus = Event.ResolveEffectiveStatus(
            eventData.Status,
            now,
            eventData.SaleStartAt,
            eventData.SaleEndAt,
            eventData.EventDate);

        return new EventCatalogDetailsDto(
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
            sections);
    }
}
