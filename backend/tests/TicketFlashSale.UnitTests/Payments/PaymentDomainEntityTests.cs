using TicketFlashSale.Modules.Payments.Contracts;
using TicketFlashSale.Modules.Payments.Data.Entities;

namespace TicketFlashSale.UnitTests.Payments;

public class PaymentDomainEntityTests
{
    [Fact]
    public void PaymentTransaction_ValidConstruction_ShouldStartPendingWithUpperCurrency()
    {
        Guid orderId = Guid.CreateVersion7();
        Guid userId = Guid.CreateVersion7();

        PaymentTransaction tx = new(orderId, userId, "MockPay", 125.50m, "usd", "mock_txn_1");

        tx.OrderId.Should().Be(orderId);
        tx.UserId.Should().Be(userId);
        tx.Provider.Should().Be("MockPay");
        tx.Amount.Should().Be(125.50m);
        tx.Currency.Should().Be("USD");
        tx.Status.Should().Be(PaymentStatus.Pending);
        tx.ProviderTransactionId.Should().Be("mock_txn_1");
    }

    [Fact]
    public void PaymentTransaction_InvalidGuards_ShouldThrow()
    {
        Guid id = Guid.CreateVersion7();

        Action emptyOrder = () => _ = new PaymentTransaction(Guid.Empty, id, "MockPay", 10m, "USD", null);
        Action emptyUser = () => _ = new PaymentTransaction(id, Guid.Empty, "MockPay", 10m, "USD", null);
        Action negativeAmount = () => _ = new PaymentTransaction(id, id, "MockPay", -1m, "USD", null);
        Action emptyProvider = () => _ = new PaymentTransaction(id, id, " ", 10m, "USD", null);

        emptyOrder.Should().Throw<ArgumentException>();
        emptyUser.Should().Throw<ArgumentException>();
        negativeAmount.Should().Throw<ArgumentOutOfRangeException>();
        emptyProvider.Should().Throw<ArgumentException>();
    }

    [Theory]
    [InlineData(PaymentStatus.Pending, PaymentStatus.Succeeded, true)]
    [InlineData(PaymentStatus.Pending, PaymentStatus.Failed, true)]
    [InlineData(PaymentStatus.Failed, PaymentStatus.Succeeded, true)]
    [InlineData(PaymentStatus.Succeeded, PaymentStatus.Refunded, true)]
    [InlineData(PaymentStatus.Refunded, PaymentStatus.Succeeded, false)]
    [InlineData(PaymentStatus.Succeeded, PaymentStatus.Failed, false)]
    [InlineData(PaymentStatus.Pending, PaymentStatus.Refunded, false)]
    [InlineData(PaymentStatus.Failed, PaymentStatus.Refunded, false)]
    public void PaymentTransaction_CanTransition_ShouldEnforceStateMachine(
        PaymentStatus from,
        PaymentStatus to,
        bool expected)
    {
        PaymentTransaction.CanTransition(from, to).Should().Be(expected);
    }

    [Fact]
    public void Refund_ValidAndInvalidGuards_ShouldBehaveCorrectly()
    {
        Guid paymentId = Guid.CreateVersion7();
        Guid orderId = Guid.CreateVersion7();

        Refund refund = new(paymentId, orderId, 99m, "usd", "Late payment", "mock_refund_1");
        refund.Currency.Should().Be("USD");
        refund.Status.Should().Be(Refund.SucceededStatus);

        Action emptyPayment = () => _ = new Refund(Guid.Empty, orderId, 10m, "USD", "reason", "ref");
        Action emptyOrder = () => _ = new Refund(paymentId, Guid.Empty, 10m, "USD", "reason", "ref");
        Action negative = () => _ = new Refund(paymentId, orderId, -0.01m, "USD", "reason", "ref");
        Action emptyReason = () => _ = new Refund(paymentId, orderId, 10m, "USD", "", "ref");

        emptyPayment.Should().Throw<ArgumentException>();
        emptyOrder.Should().Throw<ArgumentException>();
        negative.Should().Throw<ArgumentOutOfRangeException>();
        emptyReason.Should().Throw<ArgumentException>();
    }
}
