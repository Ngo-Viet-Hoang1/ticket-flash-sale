using TicketFlashSale.Modules.Payments.Contracts;
using TicketFlashSale.Modules.Payments.Data.Entities;

namespace TicketFlashSale.UnitTests.Payments;

public class PaymentDomainEntityTests
{
    [Fact]
    public void PaymentTransaction_ValidConstruction_ShouldSetStatusUpperCurrencyAndOptionalFields()
    {
        Guid orderId = Guid.CreateVersion7();
        Guid userId = Guid.CreateVersion7();

        PaymentTransaction succeeded = new(
            orderId, userId, "MockPay", 125.50m, "usd", PaymentStatus.Succeeded, "mock_txn_1", null);

        succeeded.OrderId.Should().Be(orderId);
        succeeded.UserId.Should().Be(userId);
        succeeded.Provider.Should().Be("MockPay");
        succeeded.Amount.Should().Be(125.50m);
        succeeded.Currency.Should().Be("USD");
        succeeded.Status.Should().Be(PaymentStatus.Succeeded);
        succeeded.ProviderTransactionId.Should().Be("mock_txn_1");
        succeeded.FailureReason.Should().BeNull();

        PaymentTransaction failed = new(
            orderId, userId, "MockPay", 125.50m, "usd", PaymentStatus.Failed, null, "Card declined");
        failed.Status.Should().Be(PaymentStatus.Failed);
        failed.ProviderTransactionId.Should().BeNull();
        failed.FailureReason.Should().Be("Card declined");
    }

    [Fact]
    public void PaymentTransaction_InvalidGuards_ShouldThrow()
    {
        Guid id = Guid.CreateVersion7();

        Action emptyOrder = () => _ = new PaymentTransaction(Guid.Empty, id, "MockPay", 10m, "USD", PaymentStatus.Succeeded, null, null);
        Action emptyUser = () => _ = new PaymentTransaction(id, Guid.Empty, "MockPay", 10m, "USD", PaymentStatus.Succeeded, null, null);
        Action negativeAmount = () => _ = new PaymentTransaction(id, id, "MockPay", -1m, "USD", PaymentStatus.Succeeded, null, null);
        Action emptyProvider = () => _ = new PaymentTransaction(id, id, " ", 10m, "USD", PaymentStatus.Succeeded, null, null);
        Action emptyCurrency = () => _ = new PaymentTransaction(id, id, "MockPay", 10m, " ", PaymentStatus.Succeeded, null, null);
        Action invalidStatus = () => _ = new PaymentTransaction(id, id, "MockPay", 10m, "USD", (PaymentStatus)99, null, null);

        emptyOrder.Should().Throw<ArgumentException>();
        emptyUser.Should().Throw<ArgumentException>();
        negativeAmount.Should().Throw<ArgumentOutOfRangeException>();
        emptyProvider.Should().Throw<ArgumentException>();
        emptyCurrency.Should().Throw<ArgumentException>();
        invalidStatus.Should().Throw<ArgumentOutOfRangeException>();
    }
}
