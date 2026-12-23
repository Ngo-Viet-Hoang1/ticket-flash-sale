using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using TicketFlashSale.Modules.Events.Contracts;
using TicketFlashSale.Modules.Events.Data.Entities;
using TicketFlashSale.Modules.Events.Options;

namespace TicketFlashSale.Modules.Events.Data;

internal sealed class EventsDataSeeder(
    EventsDbContext db,
    TimeProvider timeProvider,
    IOptions<SeedingOptions> seedingOptions,
    ILogger<EventsDataSeeder> logger)
{
    public static readonly Guid FlagshipVenueId = Guid.Parse("33333333-3333-3333-3333-333333333301");
    public static readonly Guid FlagshipEventId = Guid.Parse("44444444-4444-4444-4444-444444444401");
    public static readonly Guid SupernovaConcertEventId = Guid.Parse("44444444-4444-4444-4444-444444444402");
    public static readonly Guid EsportsFinalsEventId = Guid.Parse("44444444-4444-4444-4444-444444444403");
    public static readonly Guid DefaultOrganizerId = Guid.Parse("22222222-2222-2222-2222-222222222201");

    public async Task SeedAsync(CancellationToken ct = default)
    {
        if (await db.Venues.AnyAsync(ct))
        {
            logger.LogInformation("Events module database is already seeded. Skipping seeder.");
            return;
        }

        logger.LogInformation("Starting EventsDataSeeder for 1 Venue and 20 Events...");

        bool originalAutoDetect = db.ChangeTracker.AutoDetectChangesEnabled;
        db.ChangeTracker.AutoDetectChangesEnabled = false;

        try
        {
            DateTimeOffset now = timeProvider.GetUtcNow();
            SeedProfile profile = seedingOptions.Value.Profile;
            int stadiumCapacity = profile == SeedProfile.Benchmark ? 40_000 : 10_000;

            Venue stadium = new(
                FlagshipVenueId,
                "Chaotic Star Sea National Stadium",
                "1 Celestial Boulevard, Star Sea Arena Complex",
                "Star Sea Metropolis",
                stadiumCapacity);
            await db.Venues.AddAsync(stadium, ct);

            List<Section> stadiumSections = CreateSections(stadium.Id, profile);
            await db.Sections.AddRangeAsync(stadiumSections, ct);
            await db.SaveChangesAsync(ct);

            List<Seat> physicalSeats = CreatePhysicalSeats(stadiumSections);
            await db.Seats.AddRangeAsync(physicalSeats, ct);
            await db.SaveChangesAsync(ct);

            if (logger.IsEnabled(LogLevel.Information))
            {
                logger.LogInformation(
                    "Seeded 1 Venue, {SectionCount} Sections, and {SeatCount} physical seats.",
                    stadiumSections.Count,
                    physicalSeats.Count);
            }

            List<Event> events = CreateEventsCatalog(stadium.Id, now);
            await db.Events.AddRangeAsync(events, ct);

            List<TicketTier> ticketTiers = CreateTicketTiers(events);
            await db.TicketTiers.AddRangeAsync(ticketTiers, ct);
            await db.SaveChangesAsync(ct);

            if (logger.IsEnabled(LogLevel.Information))
            {
                logger.LogInformation("Seeded {EventCount} events and {TierCount} ticket tiers.", events.Count, ticketTiers.Count);
            }
        }
        finally
        {
            db.ChangeTracker.AutoDetectChangesEnabled = originalAutoDetect;
        }
    }

    public async Task<IReadOnlyList<EventSeedBlueprintDto>> GetSeedBlueprintsAsync(CancellationToken ct = default)
    {
        List<Event> nonDraftEvents = await db.Events
            .AsNoTracking()
            .Include(e => e.TicketTiers)
            .Where(e => e.Status != EventStatus.Draft)
            .OrderBy(e => e.EventDate)
            .ToListAsync(ct);

        if (nonDraftEvents.Count == 0)
        {
            return [];
        }

        List<Section> sections = await db.Sections
            .AsNoTracking()
            .Where(s => s.VenueId == FlagshipVenueId)
            .OrderBy(s => s.DisplayOrder)
            .ToListAsync(ct);

        List<Seat> physicalSeats = await db.Seats
            .AsNoTracking()
            .Where(s => s.Section.VenueId == FlagshipVenueId)
            .OrderBy(s => s.SectionId)
            .ThenBy(s => s.RowLabel)
            .ThenBy(s => s.SeatNumber)
            .ToListAsync(ct);

        List<EventSeedBlueprintDto> blueprints = new(nonDraftEvents.Count);
        foreach (Event evt in nonDraftEvents)
        {
            blueprints.Add(BuildStadiumSeedBlueprint(evt, sections, physicalSeats, evt.TicketTiers));
        }

        return blueprints;
    }

    public async Task ReSeedAsync(CancellationToken ct = default)
    {
        logger.LogWarning("ReSeeding Events module: Truncating existing tables...");
        await db.Database.ExecuteSqlRawAsync(
            "TRUNCATE TABLE events.ticket_tiers, events.events, events.seats, events.sections, events.venues RESTART IDENTITY CASCADE;",
            ct);
        await SeedAsync(ct);
    }

    internal static List<Section> CreateSections(Guid venueId, SeedProfile profile = SeedProfile.Dev)
    {
        List<Section> sections = [];
        int displayOrder = 1;
        int standCapacity = profile == SeedProfile.Benchmark ? 1_024 : 256;
        int cornerCapacity = profile == SeedProfile.Benchmark ? 784 : 196;

        // Stand A Lower Tier (center 2 blocks are VIP)
        for (int i = 1; i <= 6; i++)
        {
            string name = i is 3 or 4 ? $"VIP-A10{i}" : $"Stand A - Block A10{i}";
            string desc = i is 3 or 4 ? $"VIP Main Stand Center Front A10{i}" : $"Main Stand Lower Tier A10{i}";
            sections.Add(new Section(venueId, name, displayOrder++, standCapacity, desc));
        }

        // Stand A Upper Tier
        for (int i = 1; i <= 6; i++)
        {
            sections.Add(new Section(venueId, $"Stand A - Block A20{i}", displayOrder++, standCapacity, $"Main Stand Upper Tier A20{i}"));
        }

        // Stand B Lower Tier
        for (int i = 1; i <= 6; i++)
        {
            sections.Add(new Section(venueId, $"Stand B - Block B10{i}", displayOrder++, standCapacity, $"Opposite Stand Lower Tier B10{i}"));
        }

        // Stand B Upper Tier
        for (int i = 1; i <= 6; i++)
        {
            sections.Add(new Section(venueId, $"Stand B - Block B20{i}", displayOrder++, standCapacity, $"Opposite Stand Upper Tier B20{i}"));
        }

        // Stand C (West Goal End): 3 Lower + 3 Upper
        for (int i = 1; i <= 3; i++)
        {
            sections.Add(new Section(venueId, $"Stand C - Block C10{i}", displayOrder++, standCapacity, $"West Goal Stand Lower Tier C10{i}"));
        }

        for (int i = 1; i <= 3; i++)
        {
            sections.Add(new Section(venueId, $"Stand C - Block C20{i}", displayOrder++, standCapacity, $"West Goal Stand Upper Tier C20{i}"));
        }

        // Stand D (East Goal End): 3 Lower + 3 Upper
        for (int i = 1; i <= 3; i++)
        {
            sections.Add(new Section(venueId, $"Stand D - Block D10{i}", displayOrder++, standCapacity, $"East Goal Stand Lower Tier D10{i}"));
        }

        for (int i = 1; i <= 3; i++)
        {
            sections.Add(new Section(venueId, $"Stand D - Block D20{i}", displayOrder++, standCapacity, $"East Goal Stand Upper Tier D20{i}"));
        }

        // 4 Corners (Dev: 9,216 + 784 = 10,000; Benchmark: 36,864 + 3,136 = 40,000)
        sections.Add(new Section(venueId, "Corner A-C (North-West)", displayOrder++, cornerCapacity, "Corner connection between Stand A and C"));
        sections.Add(new Section(venueId, "Corner A-D (North-East)", displayOrder++, cornerCapacity, "Corner connection between Stand A and D"));
        sections.Add(new Section(venueId, "Corner B-C (South-West)", displayOrder++, cornerCapacity, "Corner connection between Stand B and C"));
        sections.Add(new Section(venueId, "Corner B-D (South-East)", displayOrder++, cornerCapacity, "Corner connection between Stand B and D"));

        return sections;
    }

    internal static string FormatRowLabel(int rowIndex)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(rowIndex);

        int value = rowIndex + 1;
        string label = string.Empty;
        while (value > 0)
        {
            value--;
            label = (char)('A' + (value % 26)) + label;
            value /= 26;
        }

        return label;
    }

    internal static List<Seat> CreatePhysicalSeats(List<Section> sections)
    {
        List<Seat> seats = new(sections.Sum(s => s.Capacity));

        foreach (Section section in sections)
        {
            int capacity = section.Capacity;
            int side = (int)Math.Sqrt(capacity);
            int seatsPerRow = side * side == capacity ? side : 20;
            int rowsCount = capacity / seatsPerRow;

            for (int r = 0; r < rowsCount; r++)
            {
                string rowLabel = FormatRowLabel(r);

                for (int s = 1; s <= seatsPerRow; s++)
                {
                    seats.Add(new Seat(section.Id, rowLabel, s));
                }
            }
        }

        return seats;
    }

    internal static List<Event> CreateEventsCatalog(Guid stadiumVenueId, DateTimeOffset now)
    {
        DateTimeOffset todayMidnight = new(now.Year, now.Month, now.Day, 0, 0, 0, TimeSpan.Zero);
        List<Event> events = new(20);

        // 3 OnSale stadium events
        Event flagship = new(
            FlagshipEventId,
            "Premier Grand Championship Final: Tiannan vs Moulan Plains",
            "The climactic football championship final at Chaotic Star Sea National Stadium. 10,000 reserved seats across all 40 stadium blocks.",
            stadiumVenueId,
            DefaultOrganizerId,
            eventDate: todayMidnight.AddDays(90).AddHours(20),
            saleStartAt: todayMidnight.AddDays(-2).AddHours(10),
            saleEndAt: todayMidnight.AddDays(60).AddHours(23).AddMinutes(59),
            category: EventCategory.Sports,
            bannerUrl: "/images/events/sports.jpg");
        flagship.Publish();
        flagship.OpenSale();
        events.Add(flagship);

        Event supernovaConcert = new(
            SupernovaConcertEventId,
            "Chaotic Star Sea Live: Supernova World Tour 2026",
            "A monumental stadium concert at Chaotic Star Sea National Stadium with 10,000 seats, full panoramic light production, and live sound.",
            stadiumVenueId,
            DefaultOrganizerId,
            eventDate: todayMidnight.AddDays(45).AddHours(19).AddMinutes(30),
            saleStartAt: todayMidnight.AddDays(-1).AddHours(10),
            saleEndAt: todayMidnight.AddDays(30).AddHours(23).AddMinutes(59),
            category: EventCategory.Concert,
            bannerUrl: "/images/events/concert.jpg");
        supernovaConcert.Publish();
        supernovaConcert.OpenSale();
        events.Add(supernovaConcert);

        Event esportsFinals = new(
            EsportsFinalsEventId,
            "Apex Esports Masters 2026: Global Grand Finals",
            "World-class esports teams battle on the stadium center stage in front of a packed 10,000-seat crowd at Chaotic Star Sea National Stadium.",
            stadiumVenueId,
            DefaultOrganizerId,
            eventDate: todayMidnight.AddDays(35).AddHours(18),
            saleStartAt: todayMidnight.AddDays(-1).AddHours(10),
            saleEndAt: todayMidnight.AddDays(25).AddHours(23).AddMinutes(59),
            category: EventCategory.Esports,
            bannerUrl: "/images/events/festival.jpg");
        esportsFinals.Publish();
        esportsFinals.OpenSale();
        events.Add(esportsFinals);

        // 4 Published (upcoming) stadium events
        (string Title, string Desc, int DaysUntilSale, int SaleHour, int DaysUntilEvent, int EventHour, int EventMinute, EventCategory Category, string Img)[] upcomingDefs =
        [
            ("Continental Cup Semi-Final: Crimson Wolves vs Azure Falcons",
             "High-stakes football semi-final showdown under the floodlights at Chaotic Star Sea National Stadium.",
             2, 10, 20, 16, 0, EventCategory.Sports, "/images/events/sports.jpg"),

            ("Starlight Symphony Orchestra: Echoes of the Cosmos",
             "A grand open-air orchestral performance featuring celestial arrangements across the full National Stadium bowl.",
             5, 9, 45, 20, 0, EventCategory.Symphony, "/images/events/symphony.jpg"),

            ("Neon Cyberpunk Odyssey: Electronic Soundstage 2026",
             "A high-octane electronic music festival uniting cutting-edge synthwave and stadium-scale visuals.",
             8, 12, 40, 19, 30, EventCategory.Festival, "/images/events/festival.jpg"),

            ("Celestial Rock Festival: Stadium Night Live 2026",
             "An unforgettable night of arena rock headliners performing live at Chaotic Star Sea National Stadium.",
             12, 10, 50, 18, 0, EventCategory.Concert, "/images/events/concert.jpg")
        ];

        foreach (var def in upcomingDefs)
        {
            Event evt = new(
                def.Title,
                def.Desc,
                stadiumVenueId,
                DefaultOrganizerId,
                eventDate: todayMidnight.AddDays(def.DaysUntilEvent).AddHours(def.EventHour).AddMinutes(def.EventMinute),
                saleStartAt: todayMidnight.AddDays(def.DaysUntilSale).AddHours(def.SaleHour),
                saleEndAt: todayMidnight.AddDays(def.DaysUntilSale + 7).AddHours(23).AddMinutes(59),
                category: def.Category,
                bannerUrl: def.Img);

            evt.Publish();
            events.Add(evt);
        }

        // 3 SoldOut stadium events
        (string Title, EventCategory Category, string Img)[] soldOutDefs =
        [
            ("Aurora Borealis Stadium Festival 2026", EventCategory.Festival, "/images/events/festival.jpg"),
            ("Quantum Echoes Live Tour 2026", EventCategory.Concert, "/images/events/concert.jpg"),
            ("Solaris National Stadium Derby 2026", EventCategory.Sports, "/images/events/sports.jpg")
        ];

        for (int i = 0; i < soldOutDefs.Length; i++)
        {
            Event evt = new(
                soldOutDefs[i].Title,
                "Official sold-out stadium event. All 10,000 tickets have been confirmed.",
                stadiumVenueId,
                DefaultOrganizerId,
                eventDate: todayMidnight.AddDays(15 + i * 5).AddHours(19).AddMinutes(30),
                saleStartAt: todayMidnight.AddDays(-10 - i * 2).AddHours(10),
                saleEndAt: todayMidnight.AddDays(-3 - i * 2).AddHours(23),
                category: soldOutDefs[i].Category,
                bannerUrl: soldOutDefs[i].Img);

            evt.Publish();
            evt.OpenSale();
            evt.MarkSoldOut();
            events.Add(evt);
        }

        // 5 Ended historical stadium events (1 per category)
        (string Genre, EventCategory Category)[] endedDefs =
        [
            ("Symphonic Gala", EventCategory.Symphony),
            ("Premier League Derby", EventCategory.Sports),
            ("Electronic Odyssey", EventCategory.Festival),
            ("Arena Rock Blast", EventCategory.Concert),
            ("Grand Esports Championship", EventCategory.Esports)
        ];

        for (int i = 0; i < endedDefs.Length; i++)
        {
            var g = endedDefs[i];
            int daysAgo = 100 + i * 30;

            Event evt = new(
                $"Historical Event #{i + 1}: {g.Genre} Season 2024-2025",
                "Recorded historical event at Chaotic Star Sea National Stadium. Concluded with full 10,000-seat capacity.",
                stadiumVenueId,
                DefaultOrganizerId,
                eventDate: todayMidnight.AddDays(-daysAgo).AddHours(19),
                saleStartAt: todayMidnight.AddDays(-daysAgo - 20).AddHours(10),
                saleEndAt: todayMidnight.AddDays(-daysAgo - 5).AddHours(23),
                category: g.Category,
                bannerUrl: "/images/hero-stadium.jpg");

            evt.Publish();
            evt.OpenSale();
            evt.End();
            events.Add(evt);
        }

        // 5 Draft stadium events
        string[] draftTitles =
        [
            "Summer Rock Odyssey 2026 (Planning Stage)",
            "Supernova Arena Cup 2027 (Tentative Schedule)",
            "Chaotic Star Sea Acoustic Unplugged Night",
            "Celestial Beats Stadium Blast (Under Review)",
            "Global Virtual Racing Championship 2027"
        ];

        for (int i = 0; i < draftTitles.Length; i++)
        {
            Event evt = new(
                draftTitles[i],
                "Unpublished draft event under administrative preparation.",
                stadiumVenueId,
                DefaultOrganizerId,
                eventDate: now.AddDays(90 + i * 15),
                saleStartAt: now.AddDays(60 + i * 10),
                saleEndAt: now.AddDays(75 + i * 10),
                bannerUrl: null);

            events.Add(evt);
        }

        return events;
    }

    internal static List<TicketTier> CreateTicketTiers(List<Event> events)
    {
        List<TicketTier> tiers = new(events.Count * 4);

        foreach (Event evt in events)
        {
            (decimal vip, decimal cat1, decimal cat2, decimal standard) = evt.Id switch
            {
                var id when id == FlagshipEventId => (150.00m, 100.00m, 60.00m, 35.00m),
                var id when id == SupernovaConcertEventId => (140.00m, 95.00m, 55.00m, 30.00m),
                var id when id == EsportsFinalsEventId => (120.00m, 85.00m, 50.00m, 25.00m),
                _ => (120.00m, 85.00m, 50.00m, 30.00m)
            };

            tiers.Add(new TicketTier(evt.Id, "VIP", vip, "USD", "#EAB308"));
            tiers.Add(new TicketTier(evt.Id, "CAT 1", cat1, "USD", "#3B82F6"));
            tiers.Add(new TicketTier(evt.Id, "CAT 2", cat2, "USD", "#10B981"));
            tiers.Add(new TicketTier(evt.Id, "Standard", standard, "USD", "#6B7280"));
        }

        return tiers;
    }

    internal static EventSeedBlueprintDto BuildStadiumSeedBlueprint(
        Event evt,
        IReadOnlyList<Section> sections,
        IReadOnlyList<Seat> physicalSeats,
        IEnumerable<TicketTier> ticketTiers)
    {
        List<TicketTier> eventTiers = [.. ticketTiers.Where(t => t.EventId == evt.Id)];
        TicketTier vipTier = eventTiers.First(t => t.Name == "VIP");
        TicketTier cat1Tier = eventTiers.First(t => t.Name == "CAT 1");
        TicketTier cat2Tier = eventTiers.First(t => t.Name == "CAT 2");
        TicketTier standardTier = eventTiers.First(t => t.Name == "Standard");

        Dictionary<Guid, string> sectionNames = sections.ToDictionary(s => s.Id, s => s.Name);
        List<EventSeatBlueprintDto> seatBlueprints = new(physicalSeats.Count);

        foreach (Seat seat in physicalSeats)
        {
            string secName = sectionNames.GetValueOrDefault(seat.SectionId, string.Empty);

            TicketTier assignedTier = secName switch
            {
                "VIP-A103" or "VIP-A104" => vipTier,
                "Stand A - Block A101" or "Stand A - Block A102" or "Stand A - Block A105" or "Stand A - Block A106"
                    or "Stand B - Block B102" or "Stand B - Block B103" or "Stand B - Block B104" or "Stand B - Block B105" => cat1Tier,
                _ when secName.StartsWith("Stand A - Block A2", StringComparison.OrdinalIgnoreCase)
                    || secName is "Stand B - Block B101" or "Stand B - Block B106"
                    || secName is "Stand B - Block B202" or "Stand B - Block B203" or "Stand B - Block B204" or "Stand B - Block B205" => cat2Tier,
                _ => standardTier
            };

            seatBlueprints.Add(new EventSeatBlueprintDto(
                seat.Id,
                seat.SectionId,
                secName,
                seat.RowLabel,
                seat.SeatNumber,
                assignedTier.Id,
                assignedTier.Name,
                assignedTier.Price));
        }

        return new EventSeedBlueprintDto(
            evt.Id,
            evt.Status,
            eventTiers.First().Currency,
            evt.SaleStartAt,
            evt.SaleEndAt,
            evt.EventDate,
            seatBlueprints);
    }
}
