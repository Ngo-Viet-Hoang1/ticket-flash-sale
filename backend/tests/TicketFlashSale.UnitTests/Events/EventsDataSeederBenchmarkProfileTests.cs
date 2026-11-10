using Microsoft.Extensions.Options;
using TicketFlashSale.Modules.Events.Contracts;
using TicketFlashSale.Modules.Events.Data;
using TicketFlashSale.Modules.Events.Data.Entities;
using TicketFlashSale.Modules.Events.Options;

namespace TicketFlashSale.UnitTests.Events;

public sealed class EventsDataSeederBenchmarkProfileTests
{
    private readonly DateTimeOffset _referenceNow = new(2026, 11, 19, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void SeedingOptionsValidator_ShouldAcceptDevAndBenchmark_AndRejectUndefinedProfile()
    {
        SeedingOptionsValidator validator = new();

        validator.Validate(null, new SeedingOptions { Profile = SeedProfile.Dev }).Succeeded.Should().BeTrue();
        validator.Validate(null, new SeedingOptions { Profile = SeedProfile.Benchmark }).Succeeded.Should().BeTrue();
        validator.Validate(null, new SeedingOptions { Profile = (SeedProfile)99 }).Failed.Should().BeTrue();
    }

    [Fact]
    public void CreateSectionsAndPhysicalSeats_BenchmarkProfile_ShouldGenerate40BlocksAnd40000UniqueSeats()
    {
        Guid venueId = EventsDataSeeder.FlagshipVenueId;
        List<Section> devSections = EventsDataSeeder.CreateSections(venueId, SeedProfile.Dev);
        List<Section> benchSections = EventsDataSeeder.CreateSections(venueId, SeedProfile.Benchmark);

        benchSections.Should().HaveCount(40);
        benchSections.Select(s => s.Name).Should().Equal(devSections.Select(s => s.Name));
        benchSections.Sum(s => s.Capacity).Should().Be(40_000);

        benchSections.Where(s => s.Name.StartsWith("Corner ", StringComparison.Ordinal))
            .Should().HaveCount(4)
            .And.AllSatisfy(s => s.Capacity.Should().Be(784));
        benchSections.Where(s => !s.Name.StartsWith("Corner ", StringComparison.Ordinal))
            .Should().HaveCount(36)
            .And.AllSatisfy(s => s.Capacity.Should().Be(1_024));

        foreach (Section section in benchSections)
        {
            typeof(Section).GetProperty(nameof(Section.Id))!
                .SetValue(section, Guid.NewGuid());
        }

        List<Seat> physicalSeats = EventsDataSeeder.CreatePhysicalSeats(benchSections);

        physicalSeats.Should().HaveCount(40_000);
        physicalSeats
            .Select(s => (s.SectionId, s.RowLabel, s.SeatNumber))
            .Distinct()
            .Should().HaveCount(40_000);
    }

    [Fact]
    public void BuildStadiumSeedBlueprint_BenchmarkProfile_ShouldGiveAllNonDraftEventsFull40000Seats()
    {
        Guid venueId = EventsDataSeeder.FlagshipVenueId;
        List<Section> sections = EventsDataSeeder.CreateSections(venueId, SeedProfile.Benchmark);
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
        foreach (Event evt in events.Where(e => e.Id == Guid.Empty))
        {
            typeof(Event).GetProperty(nameof(Event.Id))!
                .SetValue(evt, Guid.NewGuid());
        }

        List<TicketTier> tiers = EventsDataSeeder.CreateTicketTiers(events);
        foreach (TicketTier tier in tiers)
        {
            typeof(TicketTier).GetProperty(nameof(TicketTier.Id))!
                .SetValue(tier, Guid.NewGuid());
        }

        List<Event> nonDraftEvents = [.. events.Where(e => e.Status != EventStatus.Draft)];
        nonDraftEvents.Should().HaveCount(15);

        List<EventSeedBlueprintDto> blueprints = [.. nonDraftEvents.Select(evt =>
            EventsDataSeeder.BuildStadiumSeedBlueprint(evt, sections, physicalSeats, tiers))];

        EventSeedBlueprintDto flagship = blueprints.Single(b => b.EventId == EventsDataSeeder.FlagshipEventId);
        EventSeedBlueprintDto supernova = blueprints.Single(b => b.EventId == EventsDataSeeder.SupernovaConcertEventId);
        EventSeedBlueprintDto esports = blueprints.Single(b => b.EventId == EventsDataSeeder.EsportsFinalsEventId);

        flagship.Seats.Should().HaveCount(40_000);
        supernova.Seats.Should().HaveCount(40_000);
        esports.Seats.Should().HaveCount(40_000);

        int totalOnSaleSeats = blueprints
            .Where(b => b.Status == EventStatus.OnSale)
            .Sum(b => b.Seats.Count);
        totalOnSaleSeats.Should().Be(120_000);

        blueprints.Sum(b => b.Seats.Count).Should().Be(600_000);

        foreach (EventSeedBlueprintDto bp in blueprints)
        {
            bp.Seats.Should().HaveCount(40_000);
            bp.Seats.Select(s => s.SectionId).Distinct().Should().HaveCount(40);
            bp.Seats.Select(s => (bp.EventId, s.SeatId)).Distinct().Should().HaveCount(40_000);
        }
    }
}
