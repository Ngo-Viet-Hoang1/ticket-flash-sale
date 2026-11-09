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

    [Theory]
    [InlineData(0, "A")]
    [InlineData(25, "Z")]
    [InlineData(26, "AA")]
    [InlineData(27, "AB")]
    public void FormatRowLabel_ShouldHandleSingleAndMultiLetterRows(int rowIndex, string expected)
    {
        EventsDataSeeder.FormatRowLabel(rowIndex).Should().Be(expected);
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
    public void CreateEventsCatalog_ShouldGenerate20DiverseStadiumEvents()
    {
        Guid stadiumVenueId = EventsDataSeeder.FlagshipVenueId;

        List<Event> events = EventsDataSeeder.CreateEventsCatalog(stadiumVenueId, _referenceNow);

        events.Should().HaveCount(20);
        events.Should().AllSatisfy(e => e.VenueId.Should().Be(stadiumVenueId));

        var onSale = events.Where(e => e.Status == EventStatus.OnSale).ToList();
        onSale.Should().HaveCount(3);
        onSale.Should().AllSatisfy(e => e.IsOnSale(_referenceNow).Should().BeTrue());

        Event flagship = onSale.Single(e => e.Id == EventsDataSeeder.FlagshipEventId);
        flagship.Title.Should().Be("Premier Grand Championship Final: Solar Titans vs Nebula United");
        flagship.Category.Should().Be(EventCategory.Sports);

        onSale.Single(e => e.Id == EventsDataSeeder.SupernovaConcertEventId)
            .Category.Should().Be(EventCategory.Concert);

        onSale.Single(e => e.Id == EventsDataSeeder.EsportsFinalsEventId)
            .Category.Should().Be(EventCategory.Esports);

        var upcoming = events.Where(e => e.Status == EventStatus.Published).ToList();
        upcoming.Should().HaveCount(4);
        upcoming.Should().AllSatisfy(e => e.SaleStartAt.Should().BeAfter(_referenceNow));

        var soldOut = events.Where(e => e.Status == EventStatus.SoldOut).ToList();
        soldOut.Should().HaveCount(3);

        var past = events.Where(e => e.Status == EventStatus.Ended).ToList();
        past.Should().HaveCount(5);
        past.Should().AllSatisfy(e => e.EventDate.Should().BeBefore(_referenceNow));

        var drafts = events.Where(e => e.Status == EventStatus.Draft).ToList();
        drafts.Should().HaveCount(5);

        (onSale.Count + upcoming.Count + soldOut.Count + past.Count + drafts.Count).Should().Be(20);
    }

    [Fact]
    public void CreateTicketTiers_ShouldAssign4UniformStadiumTiersToEveryEvent()
    {
        List<Event> events = EventsDataSeeder.CreateEventsCatalog(EventsDataSeeder.FlagshipVenueId, _referenceNow);
        foreach (Event evt in events.Where(e => e.Id == Guid.Empty))
        {
            typeof(Event).GetProperty(nameof(Event.Id))!
                .SetValue(evt, Guid.NewGuid());
        }

        List<TicketTier> tiers = EventsDataSeeder.CreateTicketTiers(events);

        tiers.Should().HaveCount(20 * 4);

        foreach (Event evt in events)
        {
            var eventTiers = tiers.Where(t => t.EventId == evt.Id).ToList();
            eventTiers.Should().HaveCount(4);
            eventTiers.Select(t => t.Name).Should().BeEquivalentTo(["VIP", "CAT 1", "CAT 2", "Standard"]);
        }

        var flagshipTiers = tiers.Where(t => t.EventId == EventsDataSeeder.FlagshipEventId).ToList();
        flagshipTiers.Single(t => t.Name == "VIP").Price.Should().Be(150.00m);
        flagshipTiers.Single(t => t.Name == "CAT 1").Price.Should().Be(100.00m);
        flagshipTiers.Single(t => t.Name == "CAT 2").Price.Should().Be(60.00m);
        flagshipTiers.Single(t => t.Name == "Standard").Price.Should().Be(35.00m);

        var concertTiers = tiers.Where(t => t.EventId == EventsDataSeeder.SupernovaConcertEventId).ToList();
        concertTiers.Single(t => t.Name == "VIP").Price.Should().Be(140.00m);
        concertTiers.Single(t => t.Name == "CAT 1").Price.Should().Be(95.00m);
        concertTiers.Single(t => t.Name == "CAT 2").Price.Should().Be(55.00m);
        concertTiers.Single(t => t.Name == "Standard").Price.Should().Be(30.00m);

        var esportsTiers = tiers.Where(t => t.EventId == EventsDataSeeder.EsportsFinalsEventId).ToList();
        esportsTiers.Single(t => t.Name == "VIP").Price.Should().Be(120.00m);
        esportsTiers.Single(t => t.Name == "CAT 1").Price.Should().Be(85.00m);
        esportsTiers.Single(t => t.Name == "CAT 2").Price.Should().Be(50.00m);
        esportsTiers.Single(t => t.Name == "Standard").Price.Should().Be(25.00m);
    }

    [Fact]
    public void BuildStadiumSeedBlueprint_ShouldAssignTiersPerSectionAccurately()
    {
        Guid stadiumVenueId = EventsDataSeeder.FlagshipVenueId;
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

        List<Event> events = EventsDataSeeder.CreateEventsCatalog(stadiumVenueId, _referenceNow);
        Event flagship = events.Single(e => e.Id == EventsDataSeeder.FlagshipEventId);
        List<TicketTier> tiers = EventsDataSeeder.CreateTicketTiers(events);
        foreach (TicketTier tier in tiers)
        {
            typeof(TicketTier).GetProperty(nameof(TicketTier.Id))!
                .SetValue(tier, Guid.NewGuid());
        }

        EventSeedBlueprintDto blueprint = EventsDataSeeder.BuildStadiumSeedBlueprint(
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
}
