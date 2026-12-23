using TicketFlashSale.Modules.Booking.Contracts;
using TicketFlashSale.Modules.Booking.Data;

namespace TicketFlashSale.UnitTests.Booking;

public class BookingDataSeederLogicTests
{
    [Theory]
    [InlineData(SaleWindowStatus.OnSale)]
    [InlineData(SaleWindowStatus.Published)]
    public void BuildSeedBatch_ForOnSaleOrPublished_ShouldCreateOnlyAvailableSeats(SaleWindowStatus status)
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
            status,
            "USD",
            now.AddDays(-1),
            now.AddDays(5),
            now.AddDays(10),
            blueprints);

        BookingSeedBatch batch = BookingDataSeeder.BuildSeedBatch(seedInput, now);

        batch.Orders.Should().BeEmpty();
        batch.OrderItems.Should().BeEmpty();
        batch.Tickets.Should().BeEmpty();
        batch.EventSeats.Should().HaveCount(2);
        batch.EventSeats.Should().AllSatisfy(s =>
        {
            s.EventId.Should().Be(eventId);
            s.Status.Should().Be(nameof(EventSeatStatus.Available));
            s.OwnerUserId.Should().BeNull();
            s.HeldUntil.Should().BeNull();
            s.CurrentOrderId.Should().BeNull();
            s.UnitPrice.Should().Be(150.00m);
        });
    }

    [Theory]
    [InlineData(SaleWindowStatus.SoldOut, nameof(TicketStatus.Issued), false)]
    [InlineData(SaleWindowStatus.Ended, nameof(TicketStatus.Used), true)]
    public void BuildSeedBatch_ForSoldOutOrEnded_ShouldChunkBy4WithPaidOrdersAndUniqueTickets(
        SaleWindowStatus status,
        string expectedTicketStatus,
        bool expectCheckedInAt)
    {
        Guid eventId = Guid.NewGuid();
        Guid sectionId = Guid.NewGuid();
        Guid tierId = Guid.NewGuid();
        DateTimeOffset saleStart = new(2026, 8, 1, 10, 0, 0, TimeSpan.Zero);
        DateTimeOffset eventDate = new(2026, 9, 1, 19, 0, 0, TimeSpan.Zero);

        List<BookingSeatBlueprintDto> blueprints = [.. Enumerable.Range(1, 6)
            .Select(i => new BookingSeatBlueprintDto(
                Guid.NewGuid(), sectionId, "VIP-A103", "A", i, tierId, "VIP", 150.00m))];

        BookingEventSeedInputDto seedInput = new(
            eventId,
            status,
            "USD",
            saleStart,
            saleStart.AddDays(10),
            eventDate,
            blueprints);

        BookingSeedBatch batch = BookingDataSeeder.BuildSeedBatch(seedInput, saleStart.AddDays(20));

        batch.Orders.Should().HaveCount(2);
        batch.Orders.Select(o => o.UserId).Distinct().Should().HaveCount(2);
        batch.Orders.Select(o => o.TotalAmount).Should().Equal(600.00m, 300.00m);
        batch.Orders.Should().AllSatisfy(o => o.Status.Should().Be(nameof(OrderStatus.Paid)));

        batch.EventSeats.Should().HaveCount(6);
        batch.EventSeats.Should().AllSatisfy(s =>
        {
            s.Status.Should().Be(nameof(EventSeatStatus.Sold));
            s.OwnerUserId.Should().NotBeNull();
            s.HeldUntil.Should().BeNull();
            s.CurrentOrderId.Should().NotBeNull();
        });
        batch.EventSeats.GroupBy(s => s.OwnerUserId)
            .Should().AllSatisfy(g => g.Count().Should().BeLessThanOrEqualTo(4));

        batch.OrderItems.Should().HaveCount(6);
        batch.Tickets.Should().HaveCount(6);
        batch.Tickets.Select(t => t.TicketCode).Distinct().Should().HaveCount(6);
        batch.Tickets.Should().AllSatisfy(t =>
        {
            t.TicketCode.Length.Should().Be(36);
            t.Status.Should().Be(expectedTicketStatus);
            if (expectCheckedInAt)
            {
                t.CheckedInAt.Should().Be(eventDate.ToUniversalTime());
            }
            else
            {
                t.CheckedInAt.Should().BeNull();
            }
        });
    }
}
