using MediatR;
using NSubstitute;
using TicketFlashSale.API.Contracts;
using TicketFlashSale.API.Services;
using TicketFlashSale.Modules.Booking.Contracts;
using TicketFlashSale.Modules.Booking.Features.GetEventSectionAvailability;
using TicketFlashSale.Modules.Booking.Features.GetSectionSeatMap;
using TicketFlashSale.Modules.Events.Contracts;
using TicketFlashSale.Modules.Events.Features.GetEventDetails;
using TicketFlashSale.Modules.Events.Features.GetEventSectionInfo;

namespace TicketFlashSale.UnitTests.API;

public class EventCompositionServiceTests
{
    private readonly ISender _sender = Substitute.For<ISender>();

    [Fact]
    public async Task GetEventDetailsAsync_ShouldComposeAvailabilityAndUsePublishedFallback_WhenSectionMissingFromBooking()
    {
        Guid eventId = Guid.NewGuid();
        Guid sec1 = Guid.NewGuid();
        Guid sec2 = Guid.NewGuid();
        DateTimeOffset now = new(2026, 12, 10, 12, 0, 0, TimeSpan.Zero);

        EventCatalogDetailsDto catalog = new(
            eventId,
            "Upcoming Concert",
            "Description",
            null,
            EventStatus.Published,
            EventCategory.Concert,
            now.AddDays(30),
            now.AddDays(5),
            now.AddDays(10),
            IsOnSale: false,
            ServerTime: now,
            "USD",
            new VenueDetailsDto(Guid.NewGuid(), "Stadium", "Addr", "City", 500),
            [new TicketTierDetailsDto(Guid.NewGuid(), "VIP", 150m, "#EAB308")],
            [
                new SectionCatalogDto(sec1, "Section 1", 250),
                new SectionCatalogDto(sec2, "Section 2", 250)
            ]);

        _sender.Send(Arg.Is<GetEventDetailsQuery>(q => q.Id == eventId), Arg.Any<CancellationToken>())
            .Returns(catalog);

        _sender.Send(Arg.Is<GetEventSectionAvailabilityQuery>(q => q.EventId == eventId), Arg.Any<CancellationToken>())
            .Returns([new SectionAvailabilityDto(sec1, 180, 150m)]);

        EventCompositionService service = new(_sender);

        EventDetailsDto result = await service.GetEventDetailsAsync(eventId, CancellationToken.None);

        result.Sections.Should().HaveCount(2);
        result.Sections[0].Should().Be(new SectionOverviewDto(sec1, "Section 1", 180, 150m));
        result.Sections[1].Should().Be(new SectionOverviewDto(sec2, "Section 2", 250, StartingPrice: null));
    }

    [Fact]
    public async Task GetEventDetailsAsync_ShouldFallbackToZeroAvailable_WhenNotPublishedAndSectionMissingFromBooking()
    {
        Guid eventId = Guid.NewGuid();
        Guid sec1 = Guid.NewGuid();
        DateTimeOffset now = new(2026, 12, 10, 12, 0, 0, TimeSpan.Zero);

        EventCatalogDetailsDto catalog = new(
            eventId,
            "OnSale Concert",
            "Description",
            null,
            EventStatus.OnSale,
            EventCategory.Concert,
            now.AddDays(30),
            now.AddDays(-1),
            now.AddDays(10),
            IsOnSale: true,
            ServerTime: now,
            "USD",
            new VenueDetailsDto(Guid.NewGuid(), "Stadium", "Addr", "City", 250),
            [new TicketTierDetailsDto(Guid.NewGuid(), "VIP", 150m, "#EAB308")],
            [new SectionCatalogDto(sec1, "Section 1", 250)]);

        _sender.Send(Arg.Is<GetEventDetailsQuery>(q => q.Id == eventId), Arg.Any<CancellationToken>())
            .Returns(catalog);

        _sender.Send(Arg.Is<GetEventSectionAvailabilityQuery>(q => q.EventId == eventId), Arg.Any<CancellationToken>())
            .Returns(Array.Empty<SectionAvailabilityDto>());

        EventCompositionService service = new(_sender);

        EventDetailsDto result = await service.GetEventDetailsAsync(eventId, CancellationToken.None);

        result.Sections.Should().ContainSingle();
        result.Sections[0].Should().Be(new SectionOverviewDto(sec1, "Section 1", 0, StartingPrice: null));
    }

    [Fact]
    public async Task GetSectionSeatsAsync_ShouldComposeSectionInfoAndSeatMapWithoutCloning()
    {
        Guid eventId = Guid.NewGuid();
        Guid sectionId = Guid.NewGuid();

        EventSectionInfoDto sectionInfo = new(sectionId, "VIP-A103");
        IReadOnlyList<SeatItemDto> seats =
        [
            new(Guid.NewGuid(), "A", 1, 150m, EventSeatStatus.Available),
            new(Guid.NewGuid(), "A", 2, 150m, EventSeatStatus.Held)
        ];

        _sender.Send(Arg.Is<GetEventSectionInfoQuery>(q => q.EventId == eventId && q.SectionId == sectionId), Arg.Any<CancellationToken>())
            .Returns(sectionInfo);

        _sender.Send(Arg.Is<GetSectionSeatMapQuery>(q => q.EventId == eventId && q.SectionId == sectionId), Arg.Any<CancellationToken>())
            .Returns(seats);

        EventCompositionService service = new(_sender);

        SectionSeatMapDto result = await service.GetSectionSeatsAsync(eventId, sectionId, CancellationToken.None);

        result.SectionId.Should().Be(sectionId);
        result.SectionName.Should().Be("VIP-A103");
        result.Seats.Should().BeSameAs(seats);
    }
}
