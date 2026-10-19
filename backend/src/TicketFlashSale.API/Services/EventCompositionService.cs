using MediatR;
using TicketFlashSale.API.Contracts;
using TicketFlashSale.Modules.Booking.Contracts;
using TicketFlashSale.Modules.Booking.Features.GetEventSectionAvailability;
using TicketFlashSale.Modules.Booking.Features.GetSectionSeatMap;
using TicketFlashSale.Modules.Events.Contracts;
using TicketFlashSale.Modules.Events.Features.GetEventDetails;
using TicketFlashSale.Modules.Events.Features.GetEventSectionInfo;

namespace TicketFlashSale.API.Services;

public sealed class EventCompositionService(ISender sender)
{
    public async Task<EventDetailsDto> GetEventDetailsAsync(Guid id, CancellationToken ct)
    {
        EventCatalogDetailsDto catalog = await sender.Send(new GetEventDetailsQuery(id), ct);
        IReadOnlyList<SectionAvailabilityDto> availability =
            await sender.Send(new GetEventSectionAvailabilityQuery(id), ct);

        Dictionary<Guid, SectionAvailabilityDto> availabilityBySection =
            availability.ToDictionary(a => a.SectionId);

        List<SectionOverviewDto> sections = new(catalog.Sections.Count);
        foreach (SectionCatalogDto sec in catalog.Sections)
        {
            if (availabilityBySection.TryGetValue(sec.SectionId, out SectionAvailabilityDto? stats))
            {
                sections.Add(new SectionOverviewDto(
                    sec.SectionId,
                    sec.SectionName,
                    stats.AvailableSeats,
                    stats.StartingPrice));
            }
            else
            {
                int fallbackAvailable = catalog.Status == EventStatus.Published ? sec.Capacity : 0;
                sections.Add(new SectionOverviewDto(
                    sec.SectionId,
                    sec.SectionName,
                    fallbackAvailable,
                    StartingPrice: null));
            }
        }

        return new EventDetailsDto(
            catalog.Id,
            catalog.Title,
            catalog.Description,
            catalog.BannerUrl,
            catalog.Status,
            catalog.Category,
            catalog.EventDate,
            catalog.SaleStartAt,
            catalog.SaleEndAt,
            catalog.IsOnSale,
            catalog.ServerTime,
            catalog.Currency,
            catalog.Venue,
            catalog.TicketTiers,
            sections);
    }

    public async Task<SectionSeatMapDto> GetSectionSeatsAsync(
        Guid eventId,
        Guid sectionId,
        CancellationToken ct)
    {
        EventSectionInfoDto sectionInfo = await sender.Send(new GetEventSectionInfoQuery(eventId, sectionId), ct);
        IReadOnlyList<SeatItemDto> seats = await sender.Send(new GetSectionSeatMapQuery(eventId, sectionId), ct);

        return new SectionSeatMapDto(sectionInfo.SectionId, sectionInfo.SectionName, seats);
    }
}
