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
        Guid stadiumVenueId = EventsDataSeeder.FlagshipVenueId;
        Guid theaterVenueId = EventsDataSeeder.StarlightTheaterVenueId;

        List<Event> events = EventsDataSeeder.CreateEventsCatalog(stadiumVenueId, theaterVenueId, _referenceNow);

        events.Should().HaveCount(50);

        var onSale = events.Where(e => e.Status == EventStatus.OnSale).ToList();
        onSale.Should().HaveCount(3);
        onSale.Should().AllSatisfy(e => e.IsOnSale(_referenceNow).Should().BeTrue());

        Event flagship = onSale.Single(e => e.Id == EventsDataSeeder.FlagshipEventId);
        flagship.Title.Should().Be("Chaotic Star Sea Live: Supernova World Tour 2026");
        flagship.VenueId.Should().Be(stadiumVenueId);

        Event indieConcert = onSale.Single(e => e.Id == EventsDataSeeder.IndieConcertEventId);
        indieConcert.VenueId.Should().Be(theaterVenueId);

        Event chamberSymphony = onSale.Single(e => e.Id == EventsDataSeeder.ChamberSymphonyEventId);
        chamberSymphony.VenueId.Should().Be(theaterVenueId);

        var upcoming = events.Where(e => e.Status == EventStatus.Published).ToList();
        upcoming.Should().HaveCount(4);
        upcoming.Should().AllSatisfy(e =>
        {
            e.VenueId.Should().Be(stadiumVenueId);
            e.SaleStartAt.Should().BeAfter(_referenceNow);
        });

        var soldOut = events.Where(e => e.Status == EventStatus.SoldOut).ToList();
        soldOut.Should().HaveCount(5);

        var past = events.Where(e => e.Status == EventStatus.Ended).ToList();
        past.Should().HaveCount(33);
        past.Should().AllSatisfy(e => e.EventDate.Should().BeBefore(_referenceNow));

        var drafts = events.Where(e => e.Status == EventStatus.Draft).ToList();
        drafts.Should().HaveCount(5);

        (onSale.Count + upcoming.Count + soldOut.Count + past.Count + drafts.Count).Should().Be(50);
    }

    [Fact]
    public void CreateTicketTiers_ShouldInclude4RichTiersForFlagshipEvent()
    {
        Guid stadiumVenueId = EventsDataSeeder.FlagshipVenueId;
        Guid theaterVenueId = EventsDataSeeder.StarlightTheaterVenueId;
        List<Event> events = EventsDataSeeder.CreateEventsCatalog(stadiumVenueId, theaterVenueId, _referenceNow);

        List<TicketTier> tiers = EventsDataSeeder.CreateTicketTiers(events, EventsDataSeeder.FlagshipEventId);

        var flagshipTiers = tiers.Where(t => t.EventId == EventsDataSeeder.FlagshipEventId).ToList();
        flagshipTiers.Should().HaveCount(4);
        flagshipTiers.Select(t => t.Name).Should().Contain(["VIP", "CAT 1", "CAT 2", "Standard"]);
        flagshipTiers.Single(t => t.Name == "VIP").Price.Should().Be(150.00m);
        flagshipTiers.Single(t => t.Name == "CAT 1").Price.Should().Be(100.00m);
        flagshipTiers.Single(t => t.Name == "CAT 2").Price.Should().Be(60.00m);
        flagshipTiers.Single(t => t.Name == "Standard").Price.Should().Be(35.00m);

        var indieTiers = tiers.Where(t => t.EventId == EventsDataSeeder.IndieConcertEventId).ToList();
        indieTiers.Should().HaveCount(2);
        indieTiers.Single(t => t.Name == "VIP").Price.Should().Be(80.00m);
        indieTiers.Single(t => t.Name == "Standard").Price.Should().Be(40.00m);

        var symphonyTiers = tiers.Where(t => t.EventId == EventsDataSeeder.ChamberSymphonyEventId).ToList();
        symphonyTiers.Should().HaveCount(2);
        symphonyTiers.Single(t => t.Name == "VIP").Price.Should().Be(95.00m);
        symphonyTiers.Single(t => t.Name == "Standard").Price.Should().Be(45.00m);

        tiers.Count.Should().Be(4 + (49 * 2));
    }

    [Fact]
    public void BuildFlagshipSeedBlueprint_ShouldAssignTiersPerSectionAccurately()
    {
        Guid stadiumVenueId = EventsDataSeeder.FlagshipVenueId;
        Guid theaterVenueId = EventsDataSeeder.StarlightTheaterVenueId;
        List<Section> sections = EventsDataSeeder.CreateSections(stadiumVenueId);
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

        List<Event> events = EventsDataSeeder.CreateEventsCatalog(stadiumVenueId, theaterVenueId, _referenceNow);
        Event flagship = events.Single(e => e.Id == EventsDataSeeder.FlagshipEventId);
        List<TicketTier> tiers = EventsDataSeeder.CreateTicketTiers(events, EventsDataSeeder.FlagshipEventId);
        foreach (TicketTier tier in tiers)
        {
            typeof(TicketTier).GetProperty(nameof(TicketTier.Id))!
                .SetValue(tier, Guid.NewGuid());
        }

        EventSeedBlueprintDto blueprint = EventsDataSeeder.BuildFlagshipSeedBlueprint(
            flagship,
            sections,
            physicalSeats,
            tiers);

        blueprint.EventId.Should().Be(EventsDataSeeder.FlagshipEventId);
        blueprint.Currency.Should().Be("USD");
        blueprint.Seats.Should().HaveCount(10_000);
        blueprint.Seats
            .GroupBy(s => s.SectionId)
            .Should()
            .AllSatisfy(g => g.Select(s => s.TicketTierId).Distinct().Should().HaveCount(1));
    }

    [Fact]
    public void CreateTheaterSections_ShouldGenerate2SectionsWith200TotalCapacity()
    {
        Guid venueId = EventsDataSeeder.StarlightTheaterVenueId;

        List<Section> sections = EventsDataSeeder.CreateTheaterSections(venueId);

        sections.Should().HaveCount(2);
        sections.Sum(s => s.Capacity).Should().Be(200);
        sections.Should().AllSatisfy(s => s.VenueId.Should().Be(venueId));
        sections.Select(s => s.Name).Should().ContainInOrder("Orchestra Front", "Balcony Tier");
    }

    [Fact]
    public void CreatePhysicalSeats_ForTheaterSections_ShouldGenerate200UniqueSeats()
    {
        List<Section> theaterSections = EventsDataSeeder.CreateTheaterSections(EventsDataSeeder.StarlightTheaterVenueId);
        foreach (Section section in theaterSections)
        {
            typeof(Section).GetProperty(nameof(Section.Id))!
                .SetValue(section, Guid.NewGuid());
        }

        List<Seat> seats = EventsDataSeeder.CreatePhysicalSeats(theaterSections);

        seats.Should().HaveCount(200);
        seats.Select(s => (s.SectionId, s.RowLabel, s.SeatNumber)).Distinct().Should().HaveCount(200);
    }

    [Fact]
    public void BuildTheaterSeedBlueprint_ShouldMapOrchestraFrontToVipAndBalconyTierToStandard()
    {
        Guid stadiumVenueId = EventsDataSeeder.FlagshipVenueId;
        Guid theaterVenueId = EventsDataSeeder.StarlightTheaterVenueId;
        List<Section> sections = EventsDataSeeder.CreateTheaterSections(theaterVenueId);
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

        List<Event> events = EventsDataSeeder.CreateEventsCatalog(stadiumVenueId, theaterVenueId, _referenceNow);
        Event indieConcert = events.Single(e => e.Id == EventsDataSeeder.IndieConcertEventId);
        List<TicketTier> tiers = EventsDataSeeder.CreateTicketTiers(events, EventsDataSeeder.FlagshipEventId);
        foreach (TicketTier tier in tiers)
        {
            typeof(TicketTier).GetProperty(nameof(TicketTier.Id))!
                .SetValue(tier, Guid.NewGuid());
        }

        EventSeedBlueprintDto blueprint = EventsDataSeeder.BuildTheaterSeedBlueprint(
            indieConcert,
            sections,
            physicalSeats,
            tiers);

        blueprint.EventId.Should().Be(EventsDataSeeder.IndieConcertEventId);
        blueprint.Currency.Should().Be("USD");
        blueprint.Seats.Should().HaveCount(200);
        blueprint.Seats.Where(s => s.SectionName == "Orchestra Front")
            .Should().HaveCount(100)
            .And.AllSatisfy(s =>
            {
                s.TierName.Should().Be("VIP");
                s.UnitPrice.Should().Be(80.00m);
            });
        blueprint.Seats.Where(s => s.SectionName == "Balcony Tier")
            .Should().HaveCount(100)
            .And.AllSatisfy(s =>
            {
                s.TierName.Should().Be("Standard");
                s.UnitPrice.Should().Be(40.00m);
            });
    }
}
