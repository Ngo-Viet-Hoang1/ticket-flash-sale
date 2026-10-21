using TicketFlashSale.Modules.Booking.Contracts;
using TicketFlashSale.Modules.Booking.Data.Entities;

namespace TicketFlashSale.UnitTests.Booking;

public class BookingDomainEntityTests
{
    private readonly DateTimeOffset _now = new(2026, 12, 9, 10, 0, 0, TimeSpan.Zero);

    [Fact]
    public void EventSaleWindow_ResolveEffectiveStatus_ShouldEvaluateBoundariesAccurately()
    {
        DateTimeOffset saleStart = _now.AddHours(1);
        DateTimeOffset saleEnd = _now.AddHours(5);
        DateTimeOffset eventDate = _now.AddDays(1);

        EventSaleWindow.ResolveEffectiveStatus(SaleWindowStatus.Published, _now, saleStart, saleEnd, eventDate)
            .Should().Be(SaleWindowStatus.Published);

        EventSaleWindow.ResolveEffectiveStatus(SaleWindowStatus.Published, saleStart, saleStart, saleEnd, eventDate)
            .Should().Be(SaleWindowStatus.OnSale);

        EventSaleWindow.ResolveEffectiveStatus(SaleWindowStatus.OnSale, saleEnd.AddSeconds(1), saleStart, saleEnd, eventDate)
            .Should().Be(SaleWindowStatus.Ended);

        EventSaleWindow.ResolveEffectiveStatus(SaleWindowStatus.SoldOut, saleStart.AddHours(1), saleStart, saleEnd, eventDate)
            .Should().Be(SaleWindowStatus.SoldOut);
    }

    [Fact]
    public void EventSaleWindow_Constructor_ShouldValidateAndNormalizeCurrency()
    {
        DateTimeOffset saleStart = _now.AddHours(1);
        DateTimeOffset saleEnd = _now.AddHours(5);
        DateTimeOffset eventDate = _now.AddDays(1);

        EventSaleWindow window = new(Guid.NewGuid(), SaleWindowStatus.OnSale, saleStart, saleEnd, eventDate, "usd");
        window.Currency.Should().Be("USD");

        var actBlankCurrency = () => new EventSaleWindow(Guid.NewGuid(), SaleWindowStatus.OnSale, saleStart, saleEnd, eventDate, " ");
        actBlankCurrency.Should().Throw<ArgumentException>().WithParameterName("currency");
    }

    [Fact]
    public void Order_And_Ticket_ShouldEnforceValidTransitions()
    {
        Order paidOrder = new(Guid.NewGuid(), Guid.NewGuid(), 150.00m, "USD", _now.AddMinutes(5));
        paidOrder.Status.Should().Be(OrderStatus.Pending);
        paidOrder.MarkPaid();
        paidOrder.Status.Should().Be(OrderStatus.Paid);
        var actCancelPaid = () => paidOrder.Cancel();
        var actExpirePaid = () => paidOrder.MarkExpired();
        var actRefundRequiredPaid = () => paidOrder.MarkRefundRequired();
        actCancelPaid.Should().Throw<InvalidOperationException>();
        actExpirePaid.Should().Throw<InvalidOperationException>();
        actRefundRequiredPaid.Should().Throw<InvalidOperationException>();
        paidOrder.MarkRefunded();
        paidOrder.Status.Should().Be(OrderStatus.Refunded);

        Order expiredOrder = new(Guid.NewGuid(), Guid.NewGuid(), 150.00m, "USD", _now.AddMinutes(5));
        var actPendingRefundReq = () => expiredOrder.MarkRefundRequired();
        var actPendingRefunded = () => expiredOrder.MarkRefunded();
        actPendingRefundReq.Should().Throw<InvalidOperationException>();
        actPendingRefunded.Should().Throw<InvalidOperationException>();
        expiredOrder.MarkExpired();
        expiredOrder.Status.Should().Be(OrderStatus.Expired);
        var actPaidExpired = () => expiredOrder.MarkPaid();
        actPaidExpired.Should().Throw<InvalidOperationException>();
        expiredOrder.MarkRefundRequired();
        expiredOrder.Status.Should().Be(OrderStatus.RefundRequired);
        expiredOrder.MarkRefunded();
        expiredOrder.Status.Should().Be(OrderStatus.Refunded);

        Order cancelledOrder = new(Guid.NewGuid(), Guid.NewGuid(), 150.00m, "USD", _now.AddMinutes(5));
        cancelledOrder.Cancel();
        cancelledOrder.Status.Should().Be(OrderStatus.Cancelled);
        var actPaidCancelled = () => cancelledOrder.MarkPaid();
        actPaidCancelled.Should().Throw<InvalidOperationException>();
        cancelledOrder.MarkRefundRequired();
        cancelledOrder.Status.Should().Be(OrderStatus.RefundRequired);

        Ticket ticket = new(Guid.NewGuid(), paidOrder.EventId, Guid.NewGuid(), paidOrder.UserId, "TKT-001", "QR-PAYLOAD");
        ticket.Status.Should().Be(TicketStatus.Issued);
        ticket.MarkUsed(_now);
        ticket.Status.Should().Be(TicketStatus.Used);
        ticket.CheckedInAt.Should().Be(_now);
        var actReuse = () => ticket.MarkUsed(_now.AddMinutes(1));
        actReuse.Should().Throw<InvalidOperationException>();
        ticket.Void();
        ticket.Status.Should().Be(TicketStatus.Voided);
        var actDoubleVoid = () => ticket.Void();
        actDoubleVoid.Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public void EventSeat_Constructor_ShouldThrowArgumentException_WhenGuidIsEmpty()
    {
        var actEmptyEvent = () => new EventSeat(Guid.Empty, Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), "VIP", "A", 1, "VIP", 150m);
        var actEmptySection = () => new EventSeat(Guid.NewGuid(), Guid.Empty, Guid.NewGuid(), Guid.NewGuid(), "VIP", "A", 1, "VIP", 150m);
        var actEmptySeat = () => new EventSeat(Guid.NewGuid(), Guid.NewGuid(), Guid.Empty, Guid.NewGuid(), "VIP", "A", 1, "VIP", 150m);
        var actEmptyTier = () => new EventSeat(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.Empty, "VIP", "A", 1, "VIP", 150m);

        actEmptyEvent.Should().Throw<ArgumentException>().WithParameterName("eventId");
        actEmptySection.Should().Throw<ArgumentException>().WithParameterName("sectionId");
        actEmptySeat.Should().Throw<ArgumentException>().WithParameterName("seatId");
        actEmptyTier.Should().Throw<ArgumentException>().WithParameterName("ticketTierId");
    }

    [Fact]
    public void Order_And_OrderItem_Constructors_ShouldThrowArgumentException_WhenGuidIsEmpty()
    {
        var actEmptyUser = () => new Order(Guid.Empty, Guid.NewGuid(), 100m, "USD", _now.AddMinutes(5));
        var actEmptyEvent = () => new Order(Guid.NewGuid(), Guid.Empty, 100m, "USD", _now.AddMinutes(5));

        actEmptyUser.Should().Throw<ArgumentException>().WithParameterName("userId");
        actEmptyEvent.Should().Throw<ArgumentException>().WithParameterName("eventId");

        var actEmptyOrder = () => new OrderItem(Guid.Empty, Guid.NewGuid(), "VIP", "A-1", "VIP", 100m);
        var actEmptyEventSeat = () => new OrderItem(Guid.NewGuid(), Guid.Empty, "VIP", "A-1", "VIP", 100m);

        actEmptyOrder.Should().Throw<ArgumentException>().WithParameterName("orderId");
        actEmptyEventSeat.Should().Throw<ArgumentException>().WithParameterName("eventSeatId");
    }

    [Fact]
    public void Ticket_Constructor_ShouldThrowArgumentException_WhenGuidIsEmpty()
    {
        var actEmptyOrder = () => new Ticket(Guid.Empty, Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), "TKT-001", "QR");
        var actEmptyEvent = () => new Ticket(Guid.NewGuid(), Guid.Empty, Guid.NewGuid(), Guid.NewGuid(), "TKT-001", "QR");
        var actEmptySeat = () => new Ticket(Guid.NewGuid(), Guid.NewGuid(), Guid.Empty, Guid.NewGuid(), "TKT-001", "QR");
        var actEmptyUser = () => new Ticket(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.Empty, "TKT-001", "QR");

        actEmptyOrder.Should().Throw<ArgumentException>().WithParameterName("orderId");
        actEmptyEvent.Should().Throw<ArgumentException>().WithParameterName("eventId");
        actEmptySeat.Should().Throw<ArgumentException>().WithParameterName("eventSeatId");
        actEmptyUser.Should().Throw<ArgumentException>().WithParameterName("userId");
    }

    [Fact]
    public void Order_ExplicitIdConstructor_And_EffectiveStatus_ShouldBehaveAccurately()
    {
        var actEmptyOrderId = () => new Order(Guid.Empty, Guid.NewGuid(), Guid.NewGuid(), 100m, "USD", _now.AddMinutes(5));
        actEmptyOrderId.Should().Throw<ArgumentException>().WithParameterName("id");

        Guid explicitOrderId = Guid.CreateVersion7();
        DateTimeOffset expiresAt = _now.AddMinutes(5);
        Order pendingOrder = new(explicitOrderId, Guid.NewGuid(), Guid.NewGuid(), 250m, "usd", expiresAt);

        pendingOrder.Id.Should().Be(explicitOrderId);
        pendingOrder.Currency.Should().Be("USD");
        pendingOrder.GetEffectiveStatus(_now).Should().Be(OrderStatus.Pending);
        pendingOrder.GetEffectiveStatus(expiresAt.AddTicks(-1)).Should().Be(OrderStatus.Pending);
        pendingOrder.GetEffectiveStatus(expiresAt).Should().Be(OrderStatus.Expired);
        pendingOrder.GetEffectiveStatus(expiresAt.AddMinutes(1)).Should().Be(OrderStatus.Expired);

        pendingOrder.MarkPaid();
        pendingOrder.GetEffectiveStatus(expiresAt.AddHours(1)).Should().Be(OrderStatus.Paid);

        Order cancelledOrder = new(Guid.CreateVersion7(), Guid.NewGuid(), Guid.NewGuid(), 100m, "USD", expiresAt);
        cancelledOrder.Cancel();
        cancelledOrder.GetEffectiveStatus(expiresAt.AddHours(1)).Should().Be(OrderStatus.Cancelled);
    }

    [Fact]
    public void EventSeat_Hold_ShouldValidateIdsAndSetHoldFields()
    {
        EventSeat seat = new(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), "VIP", "A", 1, "VIP", 150m);
        DateTimeOffset heldUntil = _now.AddMinutes(5);
        Guid userId = Guid.NewGuid();
        Guid orderId = Guid.NewGuid();

        var actEmptyUser = () => seat.Hold(Guid.Empty, heldUntil, orderId);
        var actEmptyOrder = () => seat.Hold(userId, heldUntil, Guid.Empty);
        actEmptyUser.Should().Throw<ArgumentException>().WithParameterName("userId");
        actEmptyOrder.Should().Throw<ArgumentException>().WithParameterName("orderId");

        seat.Hold(userId, heldUntil, orderId);
        seat.Status.Should().Be(EventSeatStatus.Held);
        seat.OwnerUserId.Should().Be(userId);
        seat.HeldUntil.Should().Be(heldUntil);
        seat.CurrentOrderId.Should().Be(orderId);
    }
}
