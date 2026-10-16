using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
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
                logger.LogInformation("Seeded 1 Venue, 26 Blocks, and {SeatCount} physical seats.", physicalSeats.Count);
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

            List<EventSeat> flagshipSeats = CreateFlagshipEventSeats(flagshipEvent.Id, physicalSeats, ticketTiers, now);
            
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

    internal static List<Section> CreateSections(Guid venueId)
    {
        List<Section> sections = [];
        int displayOrder = 1;

        sections.Add(new Section(venueId, "VIP-A1", displayOrder++, 400, "VIP Main Stage Center Front"));
        sections.Add(new Section(venueId, "VIP-A2", displayOrder++, 400, "VIP Main Stage Center Left"));
        sections.Add(new Section(venueId, "Stand A - Block A1", displayOrder++, 400, "Main Stand Lower Tier A1"));
        sections.Add(new Section(venueId, "Stand A - Block A2", displayOrder++, 400, "Main Stand Lower Tier A2"));
        sections.Add(new Section(venueId, "Stand A - Block A3", displayOrder++, 400, "Main Stand Upper Tier A3"));
        sections.Add(new Section(venueId, "Stand A - Block A4", displayOrder++, 400, "Main Stand Upper Tier A4"));

        for (int i = 1; i <= 6; i++)
        {
            sections.Add(new Section(venueId, $"Stand B - Block B{i}", displayOrder++, 400, $"Opposite Stand Block B{i}"));
        }

        for (int i = 1; i <= 5; i++)
        {
            sections.Add(new Section(venueId, $"Stand C - Curved C{i}", displayOrder++, 400, $"North Curved Stand Block C{i}"));
        }

        for (int i = 1; i <= 5; i++)
        {
            sections.Add(new Section(venueId, $"Stand D - Curved D{i}", displayOrder++, 400, $"South Curved Stand Block D{i}"));
        }

        sections.Add(new Section(venueId, "Corner A-C (North-West)", displayOrder++, 300, "Corner connection between Stand A and C"));
        sections.Add(new Section(venueId, "Corner B-C (North-East)", displayOrder++, 300, "Corner connection between Stand B and C"));
        sections.Add(new Section(venueId, "Corner B-D (South-East)", displayOrder++, 300, "Corner connection between Stand B and D"));
        sections.Add(new Section(venueId, "Corner A-D (South-West)", displayOrder++, 300, "Corner connection between Stand A and D"));

        return sections;
    }

    internal static List<Seat> CreatePhysicalSeats(List<Section> sections)
    {
        List<Seat> seats = new(10_000);

        foreach (Section section in sections)
        {
            int capacity = section.Capacity;
            int seatsPerRow = 25;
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
        List<Event> events = new(50);

        Event flagship = new(
            FlagshipEventId,
            "Chaotic Star Sea Live: Supernova World Tour 2026",
            "The monumental flagship concert of Chaotic Star Sea at the National Stadium. Over 10,000 spectators, holographic stage effects, and state-of-the-art acoustics.",
            venueId,
            DefaultOrganizerId,
            eventDate: now.AddDays(30),
            saleStartAt: now.AddDays(-2),
            saleEndAt: now.AddDays(5),
            bannerUrl: "https://images.unsplash.com/photo-1470225620780-dba8ba36b745?auto=format&fit=crop&w=1200&q=80");
        flagship.Publish();
        flagship.OpenSale();
        events.Add(flagship);

        (string Title, string Desc, int DaysUntilSale, int DaysUntilEvent, string Img)[] upcomingDefs =
        [
            ("Premier Grand Championship: Solar Titans vs Nebula United",
             "The climactic finale of the Continental Championship at Chaotic Star Sea Stadium.",
             2, 20, "https://images.unsplash.com/photo-1508098682722-e99c43a406b2?auto=format&fit=crop&w=1200&q=80"),

            ("Starlight Symphony Orchestra: Echoes of the Cosmos",
             "A masterclass live orchestral performance featuring celestial arrangements and symphonic soundscapes.",
             5, 45, "https://images.unsplash.com/photo-1514525253161-7a46d19cd819?auto=format&fit=crop&w=1200&q=80"),

            ("Neon Cyberpunk Odyssey: Electronic Soundstage 2026",
             "A high-octane electronic music festival uniting cutting-edge synthwave and visual art.",
             8, 40, "https://images.unsplash.com/photo-1516450360452-9312f5e86fc7?auto=format&fit=crop&w=1200&q=80"),

            ("Apex Esports Masters 2026: Global Grand Finals",
             "The ultimate showdown of world-class esports teams competing in front of a packed stadium arena.",
             12, 50, "https://images.unsplash.com/photo-1492684223066-81342ee5ff30?auto=format&fit=crop&w=1200&q=80")
        ];

        foreach (var def in upcomingDefs)
        {
            Event evt = new(
                def.Title,
                def.Desc,
                venueId,
                DefaultOrganizerId,
                eventDate: now.AddDays(def.DaysUntilEvent),
                saleStartAt: now.AddDays(def.DaysUntilSale),
                saleEndAt: now.AddDays(def.DaysUntilSale + 7),
                bannerUrl: def.Img);

            evt.Publish();
            events.Add(evt);
        }

        string[] soldOutTitles =
        [
            "Aurora Borealis Stadium Festival 2026",
            "Quantum Echoes Live Tour 2026",
            "Astral Horizon World Stadium Tour",
            "Solaris Electronic Beats Festival",
            "Chronos Soundstage: Symphonic Tribute"
        ];

        for (int i = 0; i < soldOutTitles.Length; i++)
        {
            Event evt = new(
                soldOutTitles[i],
                "Official sold-out stadium event. All 10,000 tickets have been confirmed.",
                venueId,
                DefaultOrganizerId,
                eventDate: now.AddDays(15 + i * 5),
                saleStartAt: now.AddDays(-10 - i * 2),
                saleEndAt: now.AddDays(-3 - i * 2),
                bannerUrl: "https://images.unsplash.com/photo-1464375117522-1311d6a5b81f?auto=format&fit=crop&w=1200&q=80");

            evt.Publish();
            evt.OpenSale();
            evt.MarkSoldOut();
            events.Add(evt);
        }

        string[] genres = ["Symphonic Gala", "Premier League Derby", "Electronic Odyssey", "Arena Rock Blast", "Grand Esports Championship"];
        for (int i = 1; i <= 35; i++)
        {
            string genre = genres[i % genres.Length];
            int daysAgo = 100 + i * 15;

            Event evt = new(
                $"Historical Event #{i}: {genre} Season 2024-2025",
                "Recorded historical event at Chaotic Star Sea Stadium. Concluded with full capacity crowd.",
                venueId,
                DefaultOrganizerId,
                eventDate: now.AddDays(-daysAgo),
                saleStartAt: now.AddDays(-daysAgo - 20),
                saleEndAt: now.AddDays(-daysAgo - 5),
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
            new(flagshipEventId, "VIP", 3_500_000m, "VND", "#EAB308"),
            new(flagshipEventId, "CAT 1", 2_200_000m, "VND", "#3B82F6"),
            new(flagshipEventId, "CAT 2", 1_500_000m, "VND", "#10B981"),
            new(flagshipEventId, "Standard", 800_000m, "VND", "#6B7280")
        ];

        foreach (Event evt in events.Where(e => e.Id != flagshipEventId))
        {
            tiers.Add(new TicketTier(evt.Id, "VIP", 2_000_000m, "VND", "#EAB308"));
            tiers.Add(new TicketTier(evt.Id, "Standard", 500_000m, "VND", "#3B82F6"));
        }

        return tiers;
    }

    internal static List<EventSeat> CreateFlagshipEventSeats(
        Guid eventId,
        List<Seat> physicalSeats,
        List<TicketTier> ticketTiers,
        DateTimeOffset now)
    {
        List<EventSeat> eventSeats = new(10_000);

        TicketTier vipTier = ticketTiers.First(t => t.EventId == eventId && t.Name == "VIP");
        TicketTier cat1Tier = ticketTiers.First(t => t.EventId == eventId && t.Name == "CAT 1");
        TicketTier cat2Tier = ticketTiers.First(t => t.EventId == eventId && t.Name == "CAT 2");
        TicketTier standardTier = ticketTiers.First(t => t.EventId == eventId && t.Name == "Standard");

        int heldTarget = 500;
        int soldTarget = 300;
        int heldAssigned = 0;
        int soldAssigned = 0;

        foreach (Seat seat in physicalSeats)
        {
            TicketTier assignedTier = seat.RowLabel switch
            {
                "A" or "B" when heldAssigned + soldAssigned < 800 => vipTier,
                "C" or "D" or "E" or "F" => cat1Tier,
                "G" or "H" or "I" or "J" => cat2Tier,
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
