using TicketFlashSale.Modules.Events.Contracts;
using TicketFlashSale.Modules.Events.Data.Entities;

namespace TicketFlashSale.UnitTests.Events;

public class EventDomainEntityTests
{
    [Fact]
    public void Venue_ValidParameters_ShouldInstantiateCorrectly()
    {
        var venue = new Venue(
            "Chaotic Star Sea National Stadium",
            "1 Celestial Boulevard, Star Sea Arena Complex",
            "Star Sea Metropolis",
            10_000);

        venue.Name.Should().Be("Chaotic Star Sea National Stadium");
        venue.Address.Should().Be("1 Celestial Boulevard, Star Sea Arena Complex");
        venue.City.Should().Be("Star Sea Metropolis");
        venue.TotalCapacity.Should().Be(10_000);
        venue.Sections.Should().BeEmpty();
    }

    [Theory]
    [InlineData("", "Address", "City", 10_000)]
    [InlineData("   ", "Address", "City", 10_000)]
    [InlineData("Name", "", "City", 10_000)]
    [InlineData("Name", "Address", "", 10_000)]
    public void Venue_InvalidStrings_ShouldThrowArgumentException(string name, string address, string city, int capacity)
    {
        var act = () => new Venue(name, address, city, capacity);
        act.Should().Throw<ArgumentException>();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-100)]
    public void Venue_NonPositiveCapacity_ShouldThrowArgumentOutOfRangeException(int capacity)
    {
        var act = () => new Venue("Venue", "Address", "City", capacity);
        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void Section_ValidParameters_ShouldInstantiateCorrectly()
    {
        var venueId = Guid.NewGuid();
        var section = new Section(venueId, "Stand A - Block 101", 1, 350, "VIP Front Stage");

        section.VenueId.Should().Be(venueId);
        section.Name.Should().Be("Stand A - Block 101");
        section.DisplayOrder.Should().Be(1);
        section.Capacity.Should().Be(350);
        section.Description.Should().Be("VIP Front Stage");
    }

    [Fact]
    public void Seat_ValidParameters_ShouldInstantiateAndFormatLabel()
    {
        var sectionId = Guid.NewGuid();
        var seat = new Seat(sectionId, "A", 12);

        seat.SectionId.Should().Be(sectionId);
        seat.RowLabel.Should().Be("A");
        seat.SeatNumber.Should().Be(12);
        seat.GetFullLabel().Should().Be("A-12");
    }

    [Fact]
    public void Event_ValidParameters_ShouldInitializeAsDraft()
    {
        var now = DateTimeOffset.UtcNow;
        var eventDate = now.AddDays(30);
        var saleStart = now.AddDays(5);
        var saleEnd = now.AddDays(7);

        var evt = new Event(
            "Chaotic Star Sea Live: Supernova World Tour 2026",
            "Mega Concert Tour 2026",
            Guid.NewGuid(),
            Guid.NewGuid(),
            eventDate,
            saleStart,
            saleEnd);

        evt.Title.Should().Be("Chaotic Star Sea Live: Supernova World Tour 2026");
        evt.Status.Should().Be(EventStatus.Draft);
        evt.IsOnSale(now).Should().BeFalse();
        evt.IsOnSale(saleStart.AddHours(1)).Should().BeFalse(); // Still in Draft status
    }

    [Fact]
    public void Event_SaleStartAfterSaleEnd_ShouldThrowArgumentException()
    {
        var now = DateTimeOffset.UtcNow;
        var act = () => new Event(
            "Title", "Description", Guid.NewGuid(), Guid.NewGuid(),
            eventDate: now.AddDays(10),
            saleStartAt: now.AddDays(5),
            saleEndAt: now.AddDays(4));

        act.Should().Throw<ArgumentException>()
            .WithMessage("*Sale start date must be strictly earlier*");
    }

    [Fact]
    public void Event_SaleEndAfterEventDate_ShouldThrowArgumentException()
    {
        var now = DateTimeOffset.UtcNow;
        var act = () => new Event(
            "Title", "Description", Guid.NewGuid(), Guid.NewGuid(),
            eventDate: now.AddDays(5),
            saleStartAt: now.AddDays(1),
            saleEndAt: now.AddDays(6));

        act.Should().Throw<ArgumentException>()
            .WithMessage("*Sale end date cannot be after the event date*");
    }

    [Fact]
    public void Event_LifecycleTransitions_ShouldWorkCorrectly()
    {
        var now = DateTimeOffset.UtcNow;
        var evt = new Event(
            "Title", "Description", Guid.NewGuid(), Guid.NewGuid(),
            now.AddDays(30), now.AddDays(1), now.AddDays(5));

        evt.Status.Should().Be(EventStatus.Draft);

        evt.Publish();
        evt.Status.Should().Be(EventStatus.Published);

        evt.OpenSale();
        evt.Status.Should().Be(EventStatus.OnSale);

        evt.MarkSoldOut();
        evt.Status.Should().Be(EventStatus.SoldOut);

        evt.End();
        evt.Status.Should().Be(EventStatus.Ended);
    }

    [Fact]
    public void Event_InvalidLifecycleTransition_ShouldThrowInvalidOperationException()
    {
        var now = DateTimeOffset.UtcNow;
        var evt = new Event(
            "Title", "Description", Guid.NewGuid(), Guid.NewGuid(),
            now.AddDays(30), now.AddDays(1), now.AddDays(5));

        // Cannot mark sold out from Draft
        var act = () => evt.MarkSoldOut();
        act.Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public void Event_IsOnSale_ShouldReturnTrue_OnlyWhenOnSaleAndWithinWindow()
    {
        var now = DateTimeOffset.UtcNow;
        var saleStart = now.AddDays(1);
        var saleEnd = now.AddDays(5);

        var evt = new Event(
            "Title", "Description", Guid.NewGuid(), Guid.NewGuid(),
            now.AddDays(30), saleStart, saleEnd);

        evt.Publish();
        evt.OpenSale();

        evt.IsOnSale(saleStart.AddHours(-1)).Should().BeFalse();
        evt.IsOnSale(saleStart.AddHours(1)).Should().BeTrue();
        evt.IsOnSale(saleEnd.AddHours(1)).Should().BeFalse();
    }

    [Fact]
    public void TicketTier_ValidParameters_ShouldInstantiate()
    {
        var eventId = Guid.NewGuid();
        var tier = new TicketTier(eventId, "VIP", 2_500_000m, "vnd", "#FFD700");

        tier.EventId.Should().Be(eventId);
        tier.Name.Should().Be("VIP");
        tier.Price.Should().Be(2_500_000m);
        tier.Currency.Should().Be("VND");
        tier.ColorCode.Should().Be("#FFD700");
    }

    [Fact]
    public void TicketTier_NegativePrice_ShouldThrowArgumentOutOfRangeException()
    {
        var act = () => new TicketTier(Guid.NewGuid(), "Standard", -500m);
        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void EventSeat_Lifecycle_HoldAndReleaseAndConfirm_ShouldUpdateStateAndVersion()
    {
        var eventId = Guid.NewGuid();
        var sectionId = Guid.NewGuid();
        var seatId = Guid.NewGuid();
        var tierId = Guid.NewGuid();

        var eventSeat = new EventSeat(eventId, sectionId, seatId, tierId);

        eventSeat.Status.Should().Be(EventSeatStatus.Available);
        eventSeat.Version.Should().Be(0u);
        eventSeat.IsAvailable().Should().BeTrue();

        var userId = Guid.NewGuid();
        var holdUntil = DateTimeOffset.UtcNow.AddMinutes(10);

        // Hold
        eventSeat.Hold(userId, holdUntil);
        eventSeat.Status.Should().Be(EventSeatStatus.Held);
        eventSeat.HeldBy.Should().Be(userId);
        eventSeat.HoldUntil.Should().Be(holdUntil);
        eventSeat.Version.Should().Be(1u);
        eventSeat.IsAvailable().Should().BeFalse();
        eventSeat.IsHoldExpired(DateTimeOffset.UtcNow).Should().BeFalse();
        eventSeat.IsHoldExpired(holdUntil.AddSeconds(1)).Should().BeTrue();

        // Release
        eventSeat.Release();
        eventSeat.Status.Should().Be(EventSeatStatus.Available);
        eventSeat.HeldBy.Should().BeNull();
        eventSeat.HoldUntil.Should().BeNull();
        eventSeat.Version.Should().Be(2u);
        eventSeat.IsAvailable().Should().BeTrue();

        // Hold again and Confirm
        eventSeat.Hold(userId, holdUntil);
        eventSeat.Version.Should().Be(3u);

        eventSeat.Confirm();
        eventSeat.Status.Should().Be(EventSeatStatus.Sold);
        eventSeat.HoldUntil.Should().BeNull();
        eventSeat.Version.Should().Be(4u);
        eventSeat.IsAvailable().Should().BeFalse();
    }

    [Fact]
    public void Event_SaleStartEqualsSaleEnd_ShouldThrowArgumentException()
    {
        var now = DateTimeOffset.UtcNow;
        var equalTime = now.AddDays(5);
        var act = () => new Event(
            "Title", "Description", Guid.NewGuid(), Guid.NewGuid(),
            eventDate: now.AddDays(10),
            saleStartAt: equalTime,
            saleEndAt: equalTime);

        act.Should().Throw<ArgumentException>()
            .WithMessage("*Sale start date must be strictly earlier*");
    }

    [Fact]
    public void Event_SaleEndEqualsEventDate_ShouldInstantiateSuccessfully()
    {
        var now = DateTimeOffset.UtcNow;
        var sameEndAndEventDate = now.AddDays(10);
        var evt = new Event(
            "Title", "Description", Guid.NewGuid(), Guid.NewGuid(),
            eventDate: sameEndAndEventDate,
            saleStartAt: now.AddDays(1),
            saleEndAt: sameEndAndEventDate);

        evt.SaleEndAt.Should().Be(sameEndAndEventDate);
        evt.EventDate.Should().Be(sameEndAndEventDate);
    }

    [Fact]
    public void Entities_Collections_ShouldInitializeEmptyAndNeverNull()
    {
        var venue = new Venue("Venue", "Address", "City", 10_000);
        venue.Sections.Should().NotBeNull().And.BeEmpty();
        venue.Events.Should().NotBeNull().And.BeEmpty();

        var section = new Section(venue.Id, "Section", 1, 100);
        section.Seats.Should().NotBeNull().And.BeEmpty();
        section.EventSeats.Should().NotBeNull().And.BeEmpty();

        var seat = new Seat(section.Id, "A", 1);
        seat.EventSeats.Should().NotBeNull().And.BeEmpty();

        var evt = new Event("Title", "Desc", venue.Id, Guid.NewGuid(), DateTimeOffset.UtcNow.AddDays(5), DateTimeOffset.UtcNow.AddDays(1), DateTimeOffset.UtcNow.AddDays(2));
        evt.TicketTiers.Should().NotBeNull().And.BeEmpty();
        evt.EventSeats.Should().NotBeNull().And.BeEmpty();

        var tier = new TicketTier(evt.Id, "Tier", 100m);
        tier.EventSeats.Should().NotBeNull().And.BeEmpty();
    }
}
