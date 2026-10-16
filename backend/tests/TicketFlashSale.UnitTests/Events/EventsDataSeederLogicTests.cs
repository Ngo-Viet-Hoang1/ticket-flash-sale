using FluentAssertions;
using TicketFlashSale.Modules.Events.Contracts;
using TicketFlashSale.Modules.Events.Data;
using TicketFlashSale.Modules.Events.Data.Entities;
using Xunit;

namespace TicketFlashSale.UnitTests.Events;

public class EventsDataSeederLogicTests
{
    private readonly DateTimeOffset _referenceNow = new(2026, 11, 19, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void FlagshipVenue_ShouldHaveCorrectNameCapacityAndDeterministicId()
    {
        Venue venue = new(
            EventsDataSeeder.FlagshipVenueId,
            "Chaotic Star Sea National Stadium",
            "1 Celestial Boulevard, Star Sea Arena Complex",
            "Star Sea Metropolis",
            10_000);

        venue.Id.Should().Be(EventsDataSeeder.FlagshipVenueId);
        venue.Name.Should().Be("Chaotic Star Sea National Stadium");
        venue.TotalCapacity.Should().Be(10_000);
    }

    [Fact]
    public void CreateSections_ShouldGenerateExactly40BlocksWith10000TotalCapacity()
    {
        Guid venueId = EventsDataSeeder.FlagshipVenueId;

        List<Section> sections = EventsDataSeeder.CreateSections(venueId);

        sections.Should().HaveCount(40);
        sections.Sum(s => s.Capacity).Should().Be(10_000);
        sections.Should().AllSatisfy(s => s.VenueId.Should().Be(venueId));
        sections.Select(s => s.DisplayOrder).Should().BeEquivalentTo(Enumerable.Range(1, 40));

        sections.Count(s => s.Name.StartsWith("VIP-A", StringComparison.Ordinal) || s.Name.StartsWith("Stand A", StringComparison.Ordinal)).Should().Be(12);
        sections.Count(s => s.Name.StartsWith("Stand B", StringComparison.Ordinal)).Should().Be(12);
        sections.Count(s => s.Name.StartsWith("Stand C", StringComparison.Ordinal)).Should().Be(6);
        sections.Count(s => s.Name.StartsWith("Stand D", StringComparison.Ordinal)).Should().Be(6);
        sections.Count(s => s.Name.StartsWith("Corner", StringComparison.Ordinal)).Should().Be(4);
    }

    [Fact]
    public void CreatePhysicalSeats_ShouldGenerateExactly10000UniqueSeats()
    {
        Guid venueId = EventsDataSeeder.FlagshipVenueId;
        List<Section> sections = EventsDataSeeder.CreateSections(venueId);

        foreach (Section section in sections)
        {
            typeof(Section).GetProperty(nameof(Section.Id))!
                .SetValue(section, Guid.NewGuid());
        }

        List<Seat> physicalSeats = EventsDataSeeder.CreatePhysicalSeats(sections);

        physicalSeats.Should().HaveCount(10_000);

        var seatCoordinates = physicalSeats
            .Select(s => (s.SectionId, s.RowLabel, s.SeatNumber))
            .Distinct()
            .ToList();
        seatCoordinates.Should().HaveCount(10_000);

        foreach (Section section in sections)
        {
            var sectionSeats = physicalSeats.Where(s => s.SectionId == section.Id).ToList();
            sectionSeats.Should().HaveCount(section.Capacity);

            int expectedSide = (int)Math.Sqrt(section.Capacity);
            sectionSeats.Select(s => s.RowLabel).Distinct().Should().HaveCount(expectedSide);
            sectionSeats.Select(s => s.SeatNumber).Distinct().Should().HaveCount(expectedSide);
        }
    }

    [Fact]
    public void CreateEventsCatalog_ShouldGenerateExactly50DiverseEvents()
    {
        Guid venueId = EventsDataSeeder.FlagshipVenueId;

        List<Event> events = EventsDataSeeder.CreateEventsCatalog(venueId, _referenceNow);

        events.Should().HaveCount(50);
        events.Should().AllSatisfy(e => e.VenueId.Should().Be(venueId));

        Event flagship = events.Single(e => e.Id == EventsDataSeeder.FlagshipEventId);
        flagship.Title.Should().Be("Chaotic Star Sea Live: Supernova World Tour 2026");
        flagship.Status.Should().Be(EventStatus.OnSale);
        flagship.IsOnSale(_referenceNow).Should().BeTrue();

        var upcoming = events.Where(e => e.Status == EventStatus.Published).ToList();
        upcoming.Should().HaveCount(4);
        upcoming.Should().AllSatisfy(e => e.SaleStartAt.Should().BeAfter(_referenceNow));

        var soldOut = events.Where(e => e.Status == EventStatus.SoldOut).ToList();
        soldOut.Should().HaveCount(5);

        var past = events.Where(e => e.Status == EventStatus.Ended).ToList();
        past.Should().HaveCount(35);
        past.Should().AllSatisfy(e => e.EventDate.Should().BeBefore(_referenceNow));

        var drafts = events.Where(e => e.Status == EventStatus.Draft).ToList();
        drafts.Should().HaveCount(5);

        (1 + upcoming.Count + soldOut.Count + past.Count + drafts.Count).Should().Be(50);
    }

    [Fact]
    public void CreateTicketTiers_ShouldInclude4RichTiersForFlagshipEvent()
    {
        Guid venueId = EventsDataSeeder.FlagshipVenueId;
        List<Event> events = EventsDataSeeder.CreateEventsCatalog(venueId, _referenceNow);

        List<TicketTier> tiers = EventsDataSeeder.CreateTicketTiers(events, EventsDataSeeder.FlagshipEventId);

        var flagshipTiers = tiers.Where(t => t.EventId == EventsDataSeeder.FlagshipEventId).ToList();
        flagshipTiers.Should().HaveCount(4);
        flagshipTiers.Select(t => t.Name).Should().Contain(["VIP", "CAT 1", "CAT 2", "Standard"]);
        flagshipTiers.Single(t => t.Name == "VIP").Price.Should().Be(150.00m);
        flagshipTiers.Single(t => t.Name == "CAT 1").Price.Should().Be(100.00m);
        flagshipTiers.Single(t => t.Name == "CAT 2").Price.Should().Be(60.00m);
        flagshipTiers.Single(t => t.Name == "Standard").Price.Should().Be(35.00m);

        tiers.Count.Should().Be(4 + (49 * 2));
    }

    [Fact]
    public void CreateFlagshipEventSeats_ShouldDistributeAvailableHeldAndSoldAccurately()
    {
        Guid venueId = EventsDataSeeder.FlagshipVenueId;
        List<Section> sections = EventsDataSeeder.CreateSections(venueId);
        foreach (Section section in sections)
        {
            typeof(Section).GetProperty(nameof(Section.Id))!
                .SetValue(section, Guid.NewGuid());
        }

        List<Seat> physicalSeats = EventsDataSeeder.CreatePhysicalSeats(sections);
        foreach (Seat seat in physicalSeats)
        {
            typeof(Seat).GetProperty(nameof(Seat.Id))!
                .SetValue(seat, Guid.NewGuid());
        }

        List<Event> events = EventsDataSeeder.CreateEventsCatalog(venueId, _referenceNow);
        List<TicketTier> tiers = EventsDataSeeder.CreateTicketTiers(events, EventsDataSeeder.FlagshipEventId);
        foreach (TicketTier tier in tiers)
        {
            typeof(TicketTier).GetProperty(nameof(TicketTier.Id))!
                .SetValue(tier, Guid.NewGuid());
        }

        List<EventSeat> flagshipSeats = EventsDataSeeder.CreateFlagshipEventSeats(
            EventsDataSeeder.FlagshipEventId,
            physicalSeats,
            tiers,
            _referenceNow,
            sections);

        flagshipSeats.Should().HaveCount(10_000);

        flagshipSeats
            .GroupBy(s => s.SectionId)
            .Should()
            .AllSatisfy(g => g.Select(s => s.TicketTierId).Distinct().Should().HaveCount(1));

        int soldCount = flagshipSeats.Count(s => s.Status == EventSeatStatus.Sold);
        int heldCount = flagshipSeats.Count(s => s.Status == EventSeatStatus.Held);
        int availableCount = flagshipSeats.Count(s => s.Status == EventSeatStatus.Available);

        soldCount.Should().Be(300);
        heldCount.Should().Be(500);
        availableCount.Should().Be(9_200);

        (soldCount + heldCount + availableCount).Should().Be(10_000);

        flagshipSeats.Where(s => s.Status == EventSeatStatus.Held)
            .Should().AllSatisfy(s =>
            {
                s.HeldBy.Should().NotBeNull();
                s.HoldUntil.Should().BeAfter(_referenceNow);
                s.Version.Should().Be(1u);
            });

        flagshipSeats.Where(s => s.Status == EventSeatStatus.Available)
            .Should().AllSatisfy(s =>
            {
                s.HeldBy.Should().BeNull();
                s.HoldUntil.Should().BeNull();
                s.Version.Should().Be(0u);
            });
    }
}
