using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using TicketFlashSale.Modules.Events.Contracts;
using TicketFlashSale.Modules.Events.Data.Entities;

namespace TicketFlashSale.Modules.Events.Data;

internal sealed class EventsDataSeeder(
    EventsDbContext db,
    TimeProvider timeProvider,
    ILogger<EventsDataSeeder> logger)
{
    public static readonly Guid FlagshipVenueId = Guid.Parse("33333333-3333-3333-3333-333333333301");
    public static readonly Guid StarlightTheaterVenueId = Guid.Parse("33333333-3333-3333-3333-333333333302");
    public static readonly Guid FlagshipEventId = Guid.Parse("44444444-4444-4444-4444-444444444401");
    public static readonly Guid IndieConcertEventId = Guid.Parse("44444444-4444-4444-4444-444444444402");
    public static readonly Guid ChamberSymphonyEventId = Guid.Parse("44444444-4444-4444-4444-444444444403");
    public static readonly Guid DefaultOrganizerId = Guid.Parse("22222222-2222-2222-2222-222222222201");

    public async Task SeedAsync(CancellationToken ct = default)
    {
        if (await db.Venues.AnyAsync(ct))
        {
            logger.LogInformation("Events module database is already seeded. Skipping seeder.");
            return;
        }

        logger.LogInformation("Starting EventsDataSeeder for 2 Venues and 50 Events...");

        bool originalAutoDetect = db.ChangeTracker.AutoDetectChangesEnabled;
        db.ChangeTracker.AutoDetectChangesEnabled = false;

        try
        {
            DateTimeOffset now = timeProvider.GetUtcNow();

            Venue stadium = new(FlagshipVenueId, "Chaotic Star Sea National Stadium", "1 Celestial Boulevard, Star Sea Arena Complex", "Star Sea Metropolis", 10_000);
            Venue theater = new(StarlightTheaterVenueId, "Starlight Grand Theater", "88 Harmony Avenue, Civic Arts District", "Star Sea Metropolis", 200);
            await db.Venues.AddRangeAsync([stadium, theater], ct);

            List<Section> stadiumSections = CreateSections(stadium.Id);
            List<Section> theaterSections = CreateTheaterSections(theater.Id);
            List<Section> allSections = [.. stadiumSections, .. theaterSections];
            await db.Sections.AddRangeAsync(allSections, ct);
            await db.SaveChangesAsync(ct);

            List<Seat> physicalSeats = CreatePhysicalSeats(allSections);
            await db.Seats.AddRangeAsync(physicalSeats, ct);
            await db.SaveChangesAsync(ct);

            if (logger.IsEnabled(LogLevel.Information))
            {
                logger.LogInformation("Seeded 2 Venues, {SectionCount} Sections, and {SeatCount} physical seats.", allSections.Count, physicalSeats.Count);
            }

            List<Event> events = CreateEventsCatalog(stadium.Id, theater.Id, now);
            await db.Events.AddRangeAsync(events, ct);

            List<TicketTier> ticketTiers = CreateTicketTiers(events, FlagshipEventId);
            await db.TicketTiers.AddRangeAsync(ticketTiers, ct);
            await db.SaveChangesAsync(ct);

            if (logger.IsEnabled(LogLevel.Information))
            {
                logger.LogInformation("Seeded {EventCount} events and ticket tiers.", events.Count);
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

        HashSet<Guid> onSaleEventIds = [FlagshipEventId, IndieConcertEventId, ChamberSymphonyEventId];
        Guid[] onSaleVenueIds = [.. nonDraftEvents
            .Where(e => onSaleEventIds.Contains(e.Id))
            .Select(e => e.VenueId)
            .Distinct()];

        Dictionary<Guid, List<Section>> sectionsByVenue = [];
        Dictionary<Guid, List<Seat>> seatsByVenue = [];

        if (onSaleVenueIds.Length > 0)
        {
            List<Section> sections = await db.Sections
                .AsNoTracking()
                .Where(s => onSaleVenueIds.Contains(s.VenueId))
                .OrderBy(s => s.DisplayOrder)
                .ToListAsync(ct);

            List<Seat> physicalSeats = await db.Seats
                .AsNoTracking()
                .Where(s => onSaleVenueIds.Contains(s.Section.VenueId))
                .OrderBy(s => s.SectionId)
                .ThenBy(s => s.RowLabel)
                .ThenBy(s => s.SeatNumber)
                .ToListAsync(ct);

            Dictionary<Guid, Guid> sectionVenueMap = sections.ToDictionary(s => s.Id, s => s.VenueId);
            sectionsByVenue = sections.GroupBy(s => s.VenueId).ToDictionary(g => g.Key, g => g.ToList());
            seatsByVenue = physicalSeats
                .GroupBy(s => sectionVenueMap[s.SectionId])
                .ToDictionary(g => g.Key, g => g.ToList());
        }

        List<EventSeedBlueprintDto> blueprints = new(nonDraftEvents.Count);
        foreach (Event evt in nonDraftEvents)
        {
            if (evt.Id == FlagshipEventId)
            {
                blueprints.Add(BuildFlagshipSeedBlueprint(
                    evt,
                    sectionsByVenue.GetValueOrDefault(evt.VenueId, []),
                    seatsByVenue.GetValueOrDefault(evt.VenueId, []),
                    evt.TicketTiers));
            }
            else if (evt.Id == IndieConcertEventId || evt.Id == ChamberSymphonyEventId)
            {
                blueprints.Add(BuildTheaterSeedBlueprint(
                    evt,
                    sectionsByVenue.GetValueOrDefault(evt.VenueId, []),
                    seatsByVenue.GetValueOrDefault(evt.VenueId, []),
                    evt.TicketTiers));
            }
            else
            {
                blueprints.Add(new EventSeedBlueprintDto(
                    evt.Id,
                    evt.Status,
                    evt.TicketTiers.FirstOrDefault()?.Currency ?? "USD",
                    evt.SaleStartAt,
                    evt.SaleEndAt,
                    evt.EventDate,
                    []));
            }
        }

        return blueprints;
    }

    public async Task ReSeedAsync(CancellationToken ct = default)
    {
        logger.LogWarning("ReSeeding Events module: Truncating existing tables...");
        await db.Database.ExecuteSqlRawAsync(
            "TRUNCATE TABLE events.ticket_tiers, events.events, events.seats, events.sections, events.venues RESTART IDENTITY CASCADE;", ct);
        await SeedAsync(ct);
    }

    internal static List<Section> CreateSections(Guid venueId)
    {
        List<Section> sections = [];
        int displayOrder = 1;

        // Stand A Lower Tier (6 x 256 = 1,536 seats, center 2 blocks are VIP)
        for (int i = 1; i <= 6; i++)
        {
            string name = i is 3 or 4 ? $"VIP-A10{i}" : $"Stand A - Block A10{i}";
            string desc = i is 3 or 4 ? $"VIP Main Stand Center Front A10{i}" : $"Main Stand Lower Tier A10{i}";
            sections.Add(new Section(venueId, name, displayOrder++, 256, desc));
        }

        // Stand A Upper Tier (6 x 256 = 1,536 seats)
        for (int i = 1; i <= 6; i++)
        {
            sections.Add(new Section(venueId, $"Stand A - Block A20{i}", displayOrder++, 256, $"Main Stand Upper Tier A20{i}"));
        }

        // Stand B Lower Tier (6 x 256 = 1,536 seats)
        for (int i = 1; i <= 6; i++)
        {
            sections.Add(new Section(venueId, $"Stand B - Block B10{i}", displayOrder++, 256, $"Opposite Stand Lower Tier B10{i}"));
        }

        // Stand B Upper Tier (6 x 256 = 1,536 seats)
        for (int i = 1; i <= 6; i++)
        {
            sections.Add(new Section(venueId, $"Stand B - Block B20{i}", displayOrder++, 256, $"Opposite Stand Upper Tier B20{i}"));
        }

        // Stand C (West Goal End): 3 Lower + 3 Upper (6 x 256 = 1,536 seats)
        for (int i = 1; i <= 3; i++)
        {
            sections.Add(new Section(venueId, $"Stand C - Block C10{i}", displayOrder++, 256, $"West Goal Stand Lower Tier C10{i}"));
        }

        for (int i = 1; i <= 3; i++)
        {
            sections.Add(new Section(venueId, $"Stand C - Block C20{i}", displayOrder++, 256, $"West Goal Stand Upper Tier C20{i}"));
        }

        // Stand D (East Goal End): 3 Lower + 3 Upper (6 x 256 = 1,536 seats)
        for (int i = 1; i <= 3; i++)
        {
            sections.Add(new Section(venueId, $"Stand D - Block D10{i}", displayOrder++, 256, $"East Goal Stand Lower Tier D10{i}"));
        }

        for (int i = 1; i <= 3; i++)
        {
            sections.Add(new Section(venueId, $"Stand D - Block D20{i}", displayOrder++, 256, $"East Goal Stand Upper Tier D20{i}"));
        }

        // 4 Corners (4 x 196 = 784 seats; 9,216 + 784 = 10,000 total)
        sections.Add(new Section(venueId, "Corner A-C (North-West)", displayOrder++, 196, "Corner connection between Stand A and C"));
        sections.Add(new Section(venueId, "Corner A-D (North-East)", displayOrder++, 196, "Corner connection between Stand A and D"));
        sections.Add(new Section(venueId, "Corner B-C (South-West)", displayOrder++, 196, "Corner connection between Stand B and C"));
        sections.Add(new Section(venueId, "Corner B-D (South-East)", displayOrder++, 196, "Corner connection between Stand B and D"));

        return sections;
    }

    internal static List<Section> CreateTheaterSections(Guid venueId) =>
    [
        new Section(venueId, "Orchestra Front", 1, 100, "Front orchestra seating closest to the acoustic stage"),
        new Section(venueId, "Balcony Tier", 2, 100, "Elevated grand balcony seating with full stage view")
    ];

    internal static List<Seat> CreatePhysicalSeats(List<Section> sections)
    {
        List<Seat> seats = new(10_000);

        foreach (Section section in sections)
        {
            int capacity = section.Capacity;
            int side = (int)Math.Sqrt(capacity);
            int seatsPerRow = side * side == capacity ? side : 20;
            int rowsCount = capacity / seatsPerRow;

            for (int r = 0; r < rowsCount; r++)
            {
                string rowLabel = ((char)('A' + r)).ToString();

                for (int s = 1; s <= seatsPerRow; s++)
                {
                    seats.Add(new Seat(section.Id, rowLabel, s));
                }
            }
        }

        return seats;
    }

    internal static List<Event> CreateEventsCatalog(Guid stadiumVenueId, Guid theaterVenueId, DateTimeOffset now)
    {
        DateTimeOffset todayMidnight = new(now.Year, now.Month, now.Day, 0, 0, 0, TimeSpan.Zero);
        List<Event> events = new(50);

        Event flagship = new(
            FlagshipEventId,
            "Chaotic Star Sea Live: Supernova World Tour 2026",
            "The monumental flagship concert of Chaotic Star Sea at the National Stadium. Over 10,000 spectators, holographic stage effects, and state-of-the-art acoustics.",
            stadiumVenueId,
            DefaultOrganizerId,
            eventDate: todayMidnight.AddDays(90).AddHours(20),
            saleStartAt: todayMidnight.AddDays(-2).AddHours(10),
            saleEndAt: todayMidnight.AddDays(60).AddHours(23).AddMinutes(59),
            category: EventCategory.Concert,
            bannerUrl: "/images/events/concert.jpg");
        flagship.Publish();
        flagship.OpenSale();
        events.Add(flagship);

        Event indieConcert = new(
            IndieConcertEventId,
            "Midnight Acoustic Sessions: Indie Showcase 2026",
            "An intimate live acoustic showcase at Starlight Grand Theater with 200 reserved seats.",
            theaterVenueId,
            DefaultOrganizerId,
            eventDate: todayMidnight.AddDays(45).AddHours(19).AddMinutes(30),
            saleStartAt: todayMidnight.AddDays(-1).AddHours(10),
            saleEndAt: todayMidnight.AddDays(30).AddHours(23).AddMinutes(59),
            category: EventCategory.Concert,
            bannerUrl: "/images/events/concert.jpg");
        indieConcert.Publish();
        indieConcert.OpenSale();
        events.Add(indieConcert);

        Event chamberSymphony = new(
            ChamberSymphonyEventId,
            "Celestial Strings: Chamber Symphony Live",
            "Candlelit chamber orchestra night performing neoclassical arrangements at Starlight Grand Theater.",
            theaterVenueId,
            DefaultOrganizerId,
            eventDate: todayMidnight.AddDays(35).AddHours(20),
            saleStartAt: todayMidnight.AddDays(-1).AddHours(10),
            saleEndAt: todayMidnight.AddDays(25).AddHours(23).AddMinutes(59),
            category: EventCategory.Symphony,
            bannerUrl: "/images/events/symphony.jpg");
        chamberSymphony.Publish();
        chamberSymphony.OpenSale();
        events.Add(chamberSymphony);

        (string Title, string Desc, int DaysUntilSale, int SaleHour, int DaysUntilEvent, int EventHour, int EventMinute, EventCategory Category, string Img)[] upcomingDefs =
        [
            ("Premier Grand Championship: Solar Titans vs Nebula United",
             "The climactic finale of the Continental Championship at Chaotic Star Sea Stadium.",
             2, 10, 20, 16, 0, EventCategory.Sports, "/images/events/sports.jpg"),

            ("Starlight Symphony Orchestra: Echoes of the Cosmos",
             "A masterclass live orchestral performance featuring celestial arrangements and symphonic soundscapes.",
             5, 9, 45, 20, 0, EventCategory.Symphony, "/images/events/symphony.jpg"),

            ("Neon Cyberpunk Odyssey: Electronic Soundstage 2026",
             "A high-octane electronic music festival uniting cutting-edge synthwave and visual art.",
             8, 12, 40, 19, 30, EventCategory.Festival, "/images/events/festival.jpg"),

            ("Apex Esports Masters 2026: Global Grand Finals",
             "The ultimate showdown of world-class esports teams competing in front of a packed stadium arena.",
             12, 10, 50, 18, 0, EventCategory.Esports, "/images/events/festival.jpg")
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

        (string Title, EventCategory Category)[] soldOutDefs =
        [
            ("Aurora Borealis Stadium Festival 2026", EventCategory.Festival),
            ("Quantum Echoes Live Tour 2026", EventCategory.Concert),
            ("Astral Horizon World Stadium Tour", EventCategory.Concert),
            ("Solaris Electronic Beats Festival", EventCategory.Festival),
            ("Chronos Soundstage: Symphonic Tribute", EventCategory.Symphony)
        ];

        for (int i = 0; i < soldOutDefs.Length; i++)
        {
            string soldOutBanner = soldOutDefs[i].Category switch
            {
                EventCategory.Concert => "/images/events/concert.jpg",
                EventCategory.Symphony => "/images/events/symphony.jpg",
                _ => "/images/events/festival.jpg"
            };

            Event evt = new(
                soldOutDefs[i].Title,
                "Official sold-out stadium event. All 10,000 tickets have been confirmed.",
                stadiumVenueId,
                DefaultOrganizerId,
                eventDate: todayMidnight.AddDays(15 + i * 5).AddHours(19).AddMinutes(30),
                saleStartAt: todayMidnight.AddDays(-10 - i * 2).AddHours(10),
                saleEndAt: todayMidnight.AddDays(-3 - i * 2).AddHours(23),
                category: soldOutDefs[i].Category,
                bannerUrl: soldOutBanner);

            evt.Publish();
            evt.OpenSale();
            evt.MarkSoldOut();
            events.Add(evt);
        }

        (string Genre, EventCategory Category)[] genreDefs =
        [
            ("Symphonic Gala", EventCategory.Symphony),
            ("Premier League Derby", EventCategory.Sports),
            ("Electronic Odyssey", EventCategory.Festival),
            ("Arena Rock Blast", EventCategory.Concert),
            ("Grand Esports Championship", EventCategory.Esports)
        ];

        for (int i = 1; i <= 33; i++)
        {
            var g = genreDefs[i % genreDefs.Length];
            int daysAgo = 100 + i * 15;

            Event evt = new(
                $"Historical Event #{i}: {g.Genre} Season 2024-2025",
                "Recorded historical event at Chaotic Star Sea Stadium. Concluded with full capacity crowd.",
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

    internal static List<TicketTier> CreateTicketTiers(List<Event> events, Guid flagshipEventId)
    {
        List<TicketTier> tiers =
        [
            new(flagshipEventId, "VIP", 150.00m, "USD", "#EAB308"),
            new(flagshipEventId, "CAT 1", 100.00m, "USD", "#3B82F6"),
            new(flagshipEventId, "CAT 2", 60.00m, "USD", "#10B981"),
            new(flagshipEventId, "Standard", 35.00m, "USD", "#6B7280")
        ];

        foreach (Event evt in events.Where(e => e.Id != flagshipEventId))
        {
            if (evt.Id == IndieConcertEventId)
            {
                tiers.Add(new TicketTier(evt.Id, "VIP", 80.00m, "USD", "#EAB308"));
                tiers.Add(new TicketTier(evt.Id, "Standard", 40.00m, "USD", "#3B82F6"));
            }
            else if (evt.Id == ChamberSymphonyEventId)
            {
                tiers.Add(new TicketTier(evt.Id, "VIP", 95.00m, "USD", "#EAB308"));
                tiers.Add(new TicketTier(evt.Id, "Standard", 45.00m, "USD", "#3B82F6"));
            }
            else
            {
                tiers.Add(new TicketTier(evt.Id, "VIP", 120.00m, "USD", "#EAB308"));
                tiers.Add(new TicketTier(evt.Id, "Standard", 45.00m, "USD", "#3B82F6"));
            }
        }

        return tiers;
    }

    internal static EventSeedBlueprintDto BuildFlagshipSeedBlueprint(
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

    internal static EventSeedBlueprintDto BuildTheaterSeedBlueprint(
        Event evt,
        IReadOnlyList<Section> sections,
        IReadOnlyList<Seat> physicalSeats,
        IEnumerable<TicketTier> ticketTiers)
    {
        List<TicketTier> eventTiers = [.. ticketTiers.Where(t => t.EventId == evt.Id)];
        TicketTier vipTier = eventTiers.First(t => t.Name == "VIP");
        TicketTier standardTier = eventTiers.First(t => t.Name == "Standard");

        Dictionary<Guid, string> sectionNames = sections.ToDictionary(s => s.Id, s => s.Name);
        List<EventSeatBlueprintDto> seatBlueprints = new(physicalSeats.Count);

        foreach (Seat seat in physicalSeats)
        {
            string secName = sectionNames.GetValueOrDefault(seat.SectionId, string.Empty);
            TicketTier assignedTier = secName == "Orchestra Front" ? vipTier : standardTier;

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
