using TicketFlashSale.Modules.Booking.Contracts;
using TicketFlashSale.Modules.Booking.Data;
using TicketFlashSale.Modules.Booking.Data.Entities;

namespace TicketFlashSale.UnitTests.Booking;

public class BookingDataSeederLogicTests
{
    [Fact]
    public void CreateEventSeats_ShouldCreateAllAvailableSeatsWithoutOrphanedHoldsOrSales()
    {
        Guid eventId = Guid.NewGuid();
        Guid sectionId = Guid.NewGuid();
        Guid tierId = Guid.NewGuid();
        DateTimeOffset now = new(2026, 12, 9, 10, 0, 0, TimeSpan.Zero);

        List<BookingSeatBlueprintDto> blueprints =
        [
            new(Guid.NewGuid(), sectionId, "VIP-A103", "A", 1, tierId, "VIP", 150.00m),
            new(Guid.NewGuid(), sectionId, "VIP-A103", "A", 2, tierId, "VIP", 150.00m)
        ];

        BookingEventSeedInputDto seedInput = new(
            eventId,
            SaleWindowStatus.OnSale,
            "USD",
            now.AddDays(-1),
            now.AddDays(5),
            now.AddDays(10),
            blueprints);

        List<EventSeat> seats = BookingDataSeeder.CreateEventSeats(seedInput);

        seats.Should().HaveCount(2);
        seats.Should().AllSatisfy(s =>
        {
            s.EventId.Should().Be(eventId);
            s.Status.Should().Be(EventSeatStatus.Available);
            s.OwnerUserId.Should().BeNull();
            s.HeldUntil.Should().BeNull();
            s.CurrentOrderId.Should().BeNull();
            s.UnitPrice.Should().Be(150.00m);
        });
    }
}
