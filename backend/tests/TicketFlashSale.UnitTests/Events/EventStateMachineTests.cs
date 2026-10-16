using FluentAssertions;
using TicketFlashSale.Modules.Events.Contracts;
using TicketFlashSale.Modules.Events.Data.Entities;
using Xunit;

namespace TicketFlashSale.UnitTests.Events;

public class EventStateMachineTests
{
    private static Event CreateDraftEvent()
    {
        DateTimeOffset now = DateTimeOffset.UtcNow;
        return new Event(
            "Chaotic Star Sea Live: Supernova World Tour 2026",
            "Monumental Flagship Arena Concert",
            Guid.NewGuid(),
            Guid.NewGuid(),
            eventDate: now.AddDays(30),
            saleStartAt: now.AddDays(2),
            saleEndAt: now.AddDays(10));
    }

    [Fact]
    public void Event_ValidTransitions_ShouldSucceedAndPersistState()
    {
        Event evt = CreateDraftEvent();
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
    public void Event_Cancel_FromDraft_ShouldTransitionToCancelled()
    {
        Event evt = CreateDraftEvent();
        evt.Cancel();
        evt.Status.Should().Be(EventStatus.Cancelled);
    }

    [Fact]
    public void Event_Cancel_FromPublished_ShouldTransitionToCancelled()
    {
        Event evt = CreateDraftEvent();
        evt.Publish();
        evt.Cancel();
        evt.Status.Should().Be(EventStatus.Cancelled);
    }

    [Fact]
    public void Event_Cancel_FromOnSale_ShouldTransitionToCancelled()
    {
        Event evt = CreateDraftEvent();
        evt.Publish();
        evt.OpenSale();
        evt.Cancel();
        evt.Status.Should().Be(EventStatus.Cancelled);
    }

    [Fact]
    public void Event_Cancel_FromSoldOut_ShouldTransitionToCancelled()
    {
        Event evt = CreateDraftEvent();
        evt.Publish();
        evt.OpenSale();
        evt.MarkSoldOut();
        evt.Cancel();
        evt.Status.Should().Be(EventStatus.Cancelled);
    }

    [Fact]
    public void Event_Draft_CannotDirectlyOpenSaleOrMarkSoldOutOrEnd()
    {
        Event evt = CreateDraftEvent();

        var openSaleAct = () => evt.OpenSale();
        openSaleAct.Should().Throw<InvalidOperationException>();

        var soldOutAct = () => evt.MarkSoldOut();
        soldOutAct.Should().Throw<InvalidOperationException>();

        var endAct = () => evt.End();
        endAct.Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public void Event_Published_CannotDirectlyMarkSoldOutOrEnd()
    {
        Event evt = CreateDraftEvent();
        evt.Publish();

        var soldOutAct = () => evt.MarkSoldOut();
        soldOutAct.Should().Throw<InvalidOperationException>();

        var endAct = () => evt.End();
        endAct.Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public void Event_TerminalStates_CannotReopenOrPublish()
    {
        Event endedEvent = CreateDraftEvent();
        endedEvent.Publish();
        endedEvent.OpenSale();
        endedEvent.End();

        var openEndedAct = () => endedEvent.OpenSale();
        openEndedAct.Should().Throw<InvalidOperationException>();

        var publishEndedAct = () => endedEvent.Publish();
        publishEndedAct.Should().Throw<InvalidOperationException>();

        var cancelEndedAct = () => endedEvent.Cancel();
        cancelEndedAct.Should().Throw<InvalidOperationException>();

        Event cancelledEvent = CreateDraftEvent();
        cancelledEvent.Cancel();

        var publishCancelledAct = () => cancelledEvent.Publish();
        publishCancelledAct.Should().Throw<InvalidOperationException>();

        var openCancelledAct = () => cancelledEvent.OpenSale();
        openCancelledAct.Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public void Event_IsOnSale_ShouldAdhereToExactTimeBoundaries()
    {
        DateTimeOffset now = new(2026, 11, 22, 10, 0, 0, TimeSpan.Zero);
        DateTimeOffset saleStart = now.AddDays(1);
        DateTimeOffset saleEnd = now.AddDays(5);
        DateTimeOffset eventDate = now.AddDays(10);

        Event evt = new(
            "Chaotic Star Sea Live: Supernova World Tour 2026",
            "Arena Concert",
            Guid.NewGuid(),
            Guid.NewGuid(),
            eventDate,
            saleStart,
            saleEnd);

        evt.Publish();
        evt.OpenSale();

        // 1 millisecond before start
        evt.IsOnSale(saleStart.AddMilliseconds(-1)).Should().BeFalse();

        // Exact start boundary
        evt.IsOnSale(saleStart).Should().BeTrue();

        // Well within sale window
        evt.IsOnSale(saleStart.AddHours(12)).Should().BeTrue();

        // Exact end boundary
        evt.IsOnSale(saleEnd).Should().BeTrue();

        // 1 millisecond after end
        evt.IsOnSale(saleEnd.AddMilliseconds(1)).Should().BeFalse();
    }

    [Fact]
    public void Event_IsOnSale_WhenDraft_ShouldReturnFalse()
    {
        DateTimeOffset now = new(2026, 11, 22, 10, 0, 0, TimeSpan.Zero);
        Event evt = new("Title", "Desc", Guid.NewGuid(), Guid.NewGuid(), now.AddDays(10), now.AddDays(1), now.AddDays(5));
        evt.IsOnSale(now.AddDays(2)).Should().BeFalse();
    }

    [Fact]
    public void Event_IsOnSale_WhenPublishedAndBeforeSaleStart_ShouldReturnFalse()
    {
        DateTimeOffset now = new(2026, 11, 22, 10, 0, 0, TimeSpan.Zero);
        Event evt = new("Title", "Desc", Guid.NewGuid(), Guid.NewGuid(), now.AddDays(10), now.AddDays(1), now.AddDays(5));
        evt.Publish();
        evt.IsOnSale(now.AddHours(12)).Should().BeFalse();
    }

    [Fact]
    public void Event_IsOnSale_WhenPublishedAndWithinSaleWindow_ShouldReturnTrue()
    {
        DateTimeOffset now = new(2026, 11, 22, 10, 0, 0, TimeSpan.Zero);
        Event evt = new("Title", "Desc", Guid.NewGuid(), Guid.NewGuid(), now.AddDays(10), now.AddDays(1), now.AddDays(5));
        evt.Publish();
        evt.IsOnSale(now.AddDays(2)).Should().BeTrue();
    }

    [Fact]
    public void Event_IsOnSale_WhenSoldOut_ShouldReturnFalse()
    {
        DateTimeOffset now = new(2026, 11, 22, 10, 0, 0, TimeSpan.Zero);
        Event evt = new("Title", "Desc", Guid.NewGuid(), Guid.NewGuid(), now.AddDays(10), now.AddDays(1), now.AddDays(5));
        evt.Publish();
        evt.OpenSale();
        evt.MarkSoldOut();
        evt.IsOnSale(now.AddDays(2)).Should().BeFalse();
    }

    [Fact]
    public void Event_IsOnSale_WhenEnded_ShouldReturnFalse()
    {
        DateTimeOffset now = new(2026, 11, 22, 10, 0, 0, TimeSpan.Zero);
        Event evt = new("Title", "Desc", Guid.NewGuid(), Guid.NewGuid(), now.AddDays(10), now.AddDays(1), now.AddDays(5));
        evt.Publish();
        evt.OpenSale();
        evt.End();
        evt.IsOnSale(now.AddDays(2)).Should().BeFalse();
    }

    [Fact]
    public void Event_IsOnSale_WhenCancelled_ShouldReturnFalse()
    {
        DateTimeOffset now = new(2026, 11, 22, 10, 0, 0, TimeSpan.Zero);
        Event evt = new("Title", "Desc", Guid.NewGuid(), Guid.NewGuid(), now.AddDays(10), now.AddDays(1), now.AddDays(5));
        evt.Cancel();
        evt.IsOnSale(now.AddDays(2)).Should().BeFalse();
    }

    [Fact]
    public void EventSeat_HoldExpiration_ExactBoundaries()
    {
        DateTimeOffset now = new(2026, 11, 22, 12, 0, 0, TimeSpan.Zero);
        DateTimeOffset holdExpiration = now.AddMinutes(10);

        EventSeat seat = new(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());
        seat.Hold(Guid.NewGuid(), holdExpiration);

        // Before expiration
        seat.IsHoldExpired(holdExpiration.AddSeconds(-1)).Should().BeFalse();

        // Exact expiration moment
        seat.IsHoldExpired(holdExpiration).Should().BeTrue();

        // After expiration
        seat.IsHoldExpired(holdExpiration.AddSeconds(1)).Should().BeTrue();

        // Available seat never considered expired
        seat.Release();
        seat.IsHoldExpired(holdExpiration.AddSeconds(10)).Should().BeFalse();
    }

    [Fact]
    public void EventSeat_AtomicCAS_Version_IncrementsMonotonically()
    {
        EventSeat seat = new(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());
        seat.Version.Should().Be(0u);

        Guid user1 = Guid.NewGuid();
        Guid user2 = Guid.NewGuid();
        DateTimeOffset holdUntil = DateTimeOffset.UtcNow.AddMinutes(10);

        seat.Hold(user1, holdUntil);
        seat.Version.Should().Be(1u);

        seat.Release();
        seat.Version.Should().Be(2u);

        seat.Hold(user2, holdUntil);
        seat.Version.Should().Be(3u);

        seat.Confirm();
        seat.Version.Should().Be(4u);
        seat.Status.Should().Be(EventSeatStatus.Sold);
        seat.HoldUntil.Should().BeNull();
    }

    [Theory]
    [InlineData(EventStatus.Draft)]
    [InlineData(EventStatus.Cancelled)]
    [InlineData(EventStatus.Ended)]
    public void Event_ResolveEffectiveStatus_ImmutableStatuses_ShouldStayUnchangedRegardlessOfTime(EventStatus persistedStatus)
    {
        DateTimeOffset saleStart = new(2026, 11, 20, 10, 0, 0, TimeSpan.Zero);
        DateTimeOffset saleEnd = saleStart.AddDays(5);
        DateTimeOffset eventDate = saleStart.AddDays(10);

        Event.ResolveEffectiveStatus(persistedStatus, saleStart.AddDays(-1), saleStart, saleEnd, eventDate)
            .Should().Be(persistedStatus);
        Event.ResolveEffectiveStatus(persistedStatus, saleStart.AddDays(1), saleStart, saleEnd, eventDate)
            .Should().Be(persistedStatus);
        Event.ResolveEffectiveStatus(persistedStatus, saleEnd.AddDays(1), saleStart, saleEnd, eventDate)
            .Should().Be(persistedStatus);
        Event.ResolveEffectiveStatus(persistedStatus, eventDate.AddDays(1), saleStart, saleEnd, eventDate)
            .Should().Be(persistedStatus);
    }

    [Fact]
    public void Event_ResolveEffectiveStatus_WhenSoldOut_ShouldStaySoldOutBeforeEventDateAndEndAtEventDate()
    {
        DateTimeOffset saleStart = new(2026, 11, 20, 10, 0, 0, TimeSpan.Zero);
        DateTimeOffset saleEnd = saleStart.AddDays(5);
        DateTimeOffset eventDate = saleStart.AddDays(10);

        Event.ResolveEffectiveStatus(EventStatus.SoldOut, saleStart.AddDays(1), saleStart, saleEnd, eventDate)
            .Should().Be(EventStatus.SoldOut);
        Event.ResolveEffectiveStatus(EventStatus.SoldOut, saleEnd.AddDays(1), saleStart, saleEnd, eventDate)
            .Should().Be(EventStatus.SoldOut);
        Event.ResolveEffectiveStatus(EventStatus.SoldOut, eventDate.AddMilliseconds(-1), saleStart, saleEnd, eventDate)
            .Should().Be(EventStatus.SoldOut);
        Event.ResolveEffectiveStatus(EventStatus.SoldOut, eventDate, saleStart, saleEnd, eventDate)
            .Should().Be(EventStatus.Ended);
        Event.ResolveEffectiveStatus(EventStatus.SoldOut, eventDate.AddHours(1), saleStart, saleEnd, eventDate)
            .Should().Be(EventStatus.Ended);
    }

    [Fact]
    public void Event_ResolveEffectiveStatus_WhenPublished_ShouldFollowSaleAndEventWindows()
    {
        DateTimeOffset saleStart = new(2026, 11, 20, 10, 0, 0, TimeSpan.Zero);
        DateTimeOffset saleEnd = saleStart.AddDays(5);
        DateTimeOffset eventDate = saleStart.AddDays(10);

        Event.ResolveEffectiveStatus(EventStatus.Published, saleStart.AddMilliseconds(-1), saleStart, saleEnd, eventDate)
            .Should().Be(EventStatus.Published);
        Event.ResolveEffectiveStatus(EventStatus.Published, saleStart, saleStart, saleEnd, eventDate)
            .Should().Be(EventStatus.OnSale);
        Event.ResolveEffectiveStatus(EventStatus.Published, saleStart.AddDays(2), saleStart, saleEnd, eventDate)
            .Should().Be(EventStatus.OnSale);
        Event.ResolveEffectiveStatus(EventStatus.Published, saleEnd, saleStart, saleEnd, eventDate)
            .Should().Be(EventStatus.OnSale);
        Event.ResolveEffectiveStatus(EventStatus.Published, saleEnd.AddMilliseconds(1), saleStart, saleEnd, eventDate)
            .Should().Be(EventStatus.Ended);
        Event.ResolveEffectiveStatus(EventStatus.Published, eventDate, saleStart, saleEnd, eventDate)
            .Should().Be(EventStatus.Ended);
    }

    [Fact]
    public void Event_ResolveEffectiveStatus_WhenOnSale_ShouldEndAfterSaleEndOrAtEventDate()
    {
        DateTimeOffset saleStart = new(2026, 11, 20, 10, 0, 0, TimeSpan.Zero);
        DateTimeOffset saleEnd = saleStart.AddDays(5);
        DateTimeOffset eventDate = saleStart.AddDays(10);

        Event.ResolveEffectiveStatus(EventStatus.OnSale, saleStart.AddDays(2), saleStart, saleEnd, eventDate)
            .Should().Be(EventStatus.OnSale);
        Event.ResolveEffectiveStatus(EventStatus.OnSale, saleEnd.AddMilliseconds(1), saleStart, saleEnd, eventDate)
            .Should().Be(EventStatus.Ended);
        Event.ResolveEffectiveStatus(EventStatus.OnSale, eventDate, saleStart, saleEnd, eventDate)
            .Should().Be(EventStatus.Ended);
        Event.ResolveEffectiveStatus(EventStatus.OnSale, saleStart.AddDays(2), saleStart, eventDate.AddDays(2), eventDate)
            .Should().Be(EventStatus.OnSale);
        Event.ResolveEffectiveStatus(EventStatus.OnSale, eventDate, saleStart, eventDate.AddDays(2), eventDate)
            .Should().Be(EventStatus.Ended);
    }
}
