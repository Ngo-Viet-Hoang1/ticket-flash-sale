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
    public static readonly Guid FlagshipEventId = Guid.Parse("44444444-4444-4444-4444-444444444401");
    public static readonly Guid DefaultOrganizerId = Guid.Parse("22222222-2222-2222-2222-222222222201");

    public async Task SeedAsync(CancellationToken ct = default)
    {
        if (await db.Venues.AnyAsync(ct))
        {
            logger.LogInformation("Events module database is already seeded. Skipping seeder.");
            return;
        }

        logger.LogInformation("Starting EventsDataSeeder for Chaotic Star Sea National Stadium and 50 Events...");

        bool originalAutoDetect = db.ChangeTracker.AutoDetectChangesEnabled;
        db.ChangeTracker.AutoDetectChangesEnabled = false;

        try
        {
            DateTimeOffset now = timeProvider.GetUtcNow();

            Venue venue = new(FlagshipVenueId, "Chaotic Star Sea National Stadium", "1 Celestial Boulevard, Star Sea Arena Complex", "Star Sea Metropolis", 10_000);
            db.Venues.Add(venue);

            List<Section> sections = CreateSections(venue.Id);
            await db.Sections.AddRangeAsync(sections, ct);
            await db.SaveChangesAsync(ct);

            List<Seat> physicalSeats = CreatePhysicalSeats(sections);
            await db.Seats.AddRangeAsync(physicalSeats, ct);
            await db.SaveChangesAsync(ct);

            if (logger.IsEnabled(LogLevel.Information))
            {
                logger.LogInformation("Seeded 1 Venue, {SectionCount} Blocks, and {SeatCount} physical seats.", sections.Count, physicalSeats.Count);
            }

            List<Event> events = CreateEventsCatalog(venue.Id, now);
            await db.Events.AddRangeAsync(events, ct);

            Event flagshipEvent = events.First(e => e.Id == FlagshipEventId);
            List<TicketTier> ticketTiers = CreateTicketTiers(events, flagshipEvent.Id);
            await db.TicketTiers.AddRangeAsync(ticketTiers, ct);
            await db.SaveChangesAsync(ct);

            if (logger.IsEnabled(LogLevel.Information))
            {
                logger.LogInformation("Seeded {EventCount} events and ticket tiers.", events.Count);
            }

            List<EventSeat> flagshipSeats = CreateFlagshipEventSeats(flagshipEvent.Id, physicalSeats, ticketTiers, now, sections);
            
            foreach (EventSeat[] batch in flagshipSeats.Chunk(2000))
            {
                await db.EventSeats.AddRangeAsync(batch, ct);
                await db.SaveChangesAsync(ct);
            }

            if (logger.IsEnabled(LogLevel.Information))
            {
                logger.LogInformation(
                    "Successfully seeded Flagship Event inventory: {TotalSeats} EventSeats (Available: {Available}, Held: {Held}, Sold: {Sold}).",
                    flagshipSeats.Count,
                    flagshipSeats.Count(s => s.Status == EventSeatStatus.Available),
                    flagshipSeats.Count(s => s.Status == EventSeatStatus.Held),
                    flagshipSeats.Count(s => s.Status == EventSeatStatus.Sold));
            }
        }
        finally
        {
            db.ChangeTracker.AutoDetectChangesEnabled = originalAutoDetect;
        }
    }

    public async Task ResetFlagshipInventoryAsync(CancellationToken ct = default)
    {
        int affected = await db.EventSeats
            .Where(es => es.EventId == FlagshipEventId)
            .ExecuteUpdateAsync(s => s
                .SetProperty(e => e.Status, EventSeatStatus.Available)
                .SetProperty(e => e.HeldBy, (Guid?)null)
                .SetProperty(e => e.HoldUntil, (DateTimeOffset?)null)
                .SetProperty(e => e.Version, 0u), ct);

        if (logger.IsEnabled(LogLevel.Information))
        {
            logger.LogInformation("Reset flagship inventory for {EventId}: {Count} seats reset to Available.", FlagshipEventId, affected);
        }
    }

    public async Task ReSeedAsync(CancellationToken ct = default)
    {
        logger.LogWarning("ReSeeding Events module: Truncating existing tables...");
        await db.Database.ExecuteSqlRawAsync(
            "TRUNCATE TABLE events.event_seats, events.ticket_tiers, events.events, events.seats, events.sections, events.venues RESTART IDENTITY CASCADE;", ct);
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

    internal static List<Event> CreateEventsCatalog(Guid venueId, DateTimeOffset now)
    {
        DateTimeOffset todayMidnight = new(now.Year, now.Month, now.Day, 0, 0, 0, TimeSpan.Zero);
        List<Event> events = new(50);

        Event flagship = new(
            FlagshipEventId,
            "Chaotic Star Sea Live: Supernova World Tour 2026",
            "The monumental flagship concert of Chaotic Star Sea at the National Stadium. Over 10,000 spectators, holographic stage effects, and state-of-the-art acoustics.",
            venueId,
            DefaultOrganizerId,
            eventDate: todayMidnight.AddDays(90).AddHours(20),
            saleStartAt: todayMidnight.AddDays(-2).AddHours(10),
            saleEndAt: todayMidnight.AddDays(60).AddHours(23).AddMinutes(59),
            category: EventCategory.Concert,
            bannerUrl: "https://images.unsplash.com/photo-1470225620780-dba8ba36b745?auto=format&fit=crop&w=1200&q=80");
        flagship.Publish();
        flagship.OpenSale();
        events.Add(flagship);

        (string Title, string Desc, int DaysUntilSale, int SaleHour, int DaysUntilEvent, int EventHour, int EventMinute, EventCategory Category, string Img)[] upcomingDefs =
        [
            ("Premier Grand Championship: Solar Titans vs Nebula United",
             "The climactic finale of the Continental Championship at Chaotic Star Sea Stadium.",
             2, 10, 20, 16, 0, EventCategory.Sports, "https://images.unsplash.com/photo-1540747913346-19e32dc3e97e?auto=format&fit=crop&w=1200&q=80"),

            ("Starlight Symphony Orchestra: Echoes of the Cosmos",
             "A masterclass live orchestral performance featuring celestial arrangements and symphonic soundscapes.",
             5, 9, 45, 20, 0, EventCategory.Symphony, "https://images.unsplash.com/photo-1514525253161-7a46d19cd819?auto=format&fit=crop&w=1200&q=80"),

            ("Neon Cyberpunk Odyssey: Electronic Soundstage 2026",
             "A high-octane electronic music festival uniting cutting-edge synthwave and visual art.",
             8, 12, 40, 19, 30, EventCategory.Festival, "https://images.unsplash.com/photo-1516450360452-9312f5e86fc7?auto=format&fit=crop&w=1200&q=80"),

            ("Apex Esports Masters 2026: Global Grand Finals",
             "The ultimate showdown of world-class esports teams competing in front of a packed stadium arena.",
             12, 10, 50, 18, 0, EventCategory.Esports, "https://images.unsplash.com/photo-1492684223066-81342ee5ff30?auto=format&fit=crop&w=1200&q=80")
        ];

        foreach (var def in upcomingDefs)
        {
            Event evt = new(
                def.Title,
                def.Desc,
                venueId,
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
            Event evt = new(
                soldOutDefs[i].Title,
                "Official sold-out stadium event. All 10,000 tickets have been confirmed.",
                venueId,
                DefaultOrganizerId,
                eventDate: todayMidnight.AddDays(15 + i * 5).AddHours(19).AddMinutes(30),
                saleStartAt: todayMidnight.AddDays(-10 - i * 2).AddHours(10),
                saleEndAt: todayMidnight.AddDays(-3 - i * 2).AddHours(23),
                category: soldOutDefs[i].Category,
                bannerUrl: "https://images.unsplash.com/photo-1464375117522-1311d6a5b81f?auto=format&fit=crop&w=1200&q=80");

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

        for (int i = 1; i <= 35; i++)
        {
            var g = genreDefs[i % genreDefs.Length];
            int daysAgo = 100 + i * 15;

            Event evt = new(
                $"Historical Event #{i}: {g.Genre} Season 2024-2025",
                "Recorded historical event at Chaotic Star Sea Stadium. Concluded with full capacity crowd.",
                venueId,
                DefaultOrganizerId,
                eventDate: todayMidnight.AddDays(-daysAgo).AddHours(19),
                saleStartAt: todayMidnight.AddDays(-daysAgo - 20).AddHours(10),
                saleEndAt: todayMidnight.AddDays(-daysAgo - 5).AddHours(23),
                category: g.Category,
                bannerUrl: "https://images.unsplash.com/photo-1501386761578-eac5c94b800a?auto=format&fit=crop&w=1200&q=80");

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
                venueId,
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
            tiers.Add(new TicketTier(evt.Id, "VIP", 120.00m, "USD", "#EAB308"));
            tiers.Add(new TicketTier(evt.Id, "Standard", 45.00m, "USD", "#3B82F6"));
        }

        return tiers;
    }

    internal static List<EventSeat> CreateFlagshipEventSeats(
        Guid eventId,
        List<Seat> physicalSeats,
        List<TicketTier> ticketTiers,
        DateTimeOffset now,
        List<Section>? sections = null)
    {
        List<EventSeat> eventSeats = new(10_000);

        TicketTier vipTier = ticketTiers.First(t => t.EventId == eventId && t.Name == "VIP");
        TicketTier cat1Tier = ticketTiers.First(t => t.EventId == eventId && t.Name == "CAT 1");
        TicketTier cat2Tier = ticketTiers.First(t => t.EventId == eventId && t.Name == "CAT 2");
        TicketTier standardTier = ticketTiers.First(t => t.EventId == eventId && t.Name == "Standard");

        Dictionary<Guid, string> sectionNames = sections?
            .ToDictionary(s => s.Id, s => s.Name) ?? [];

        int heldTarget = 500;
        int soldTarget = 300;
        int heldAssigned = 0;
        int soldAssigned = 0;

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

            EventSeat eventSeat = new(eventId, seat.SectionId, seat.Id, assignedTier.Id);

            if (soldAssigned < soldTarget && assignedTier == vipTier)
            {
                eventSeat.Confirm();
                soldAssigned++;
            }
            else if (heldAssigned < heldTarget && seat.SeatNumber <= 3)
            {
                eventSeat.Hold(Guid.NewGuid(), now.AddMinutes(8));
                heldAssigned++;
            }

            eventSeats.Add(eventSeat);
        }

        return eventSeats;
    }
}
