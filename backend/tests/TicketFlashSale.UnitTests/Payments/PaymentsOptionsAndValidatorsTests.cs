using Microsoft.Extensions.Options;
using TicketFlashSale.Modules.Payments.Contracts;
using TicketFlashSale.Modules.Payments.Features.BeginWebhookProcessing;
using TicketFlashSale.Modules.Payments.Features.CreatePendingPayment;
using TicketFlashSale.Modules.Payments.Features.GetPaymentById;
using TicketFlashSale.Modules.Payments.Features.RecordRefund;
using TicketFlashSale.Modules.Payments.Options;

namespace TicketFlashSale.UnitTests.Payments;

public class PaymentsOptionsAndValidatorsTests
{
    [Fact]
    public void PaymentsOptionsValidator_ShortSecretOrInvalidMockSimulation_ShouldFail()
    {
        PaymentsOptionsValidator validator = new();

        ValidateOptionsResult shortSecret = validator.Validate(null, new PaymentsOptions
        {
            Provider = "MockPay",
            WebhookSecret = "too-short",
            EnableMockSimulation = true
        });
        shortSecret.Failed.Should().BeTrue();

        ValidateOptionsResult badSimProvider = validator.Validate(null, new PaymentsOptions
        {
            Provider = "PayPalSandbox",
            WebhookSecret = new string('x', 32),
            EnableMockSimulation = true
        });
        badSimProvider.Failed.Should().BeTrue();

        ValidateOptionsResult valid = validator.Validate(null, new PaymentsOptions
        {
            Provider = "MockPay",
            WebhookSecret = new string('x', 32),
            EnableMockSimulation = true
        });
        valid.Succeeded.Should().BeTrue();
    }

    [Fact]
    public void PaymentValidators_InvalidInputs_ShouldHaveErrors()
    {
        CreateOrGetPendingPaymentCommandValidator checkoutValidator = new();
        checkoutValidator.Validate(new CreateOrGetPendingPaymentCommand(Guid.Empty, Guid.Empty, -5m, "US"))
            .IsValid.Should().BeFalse();

        BeginWebhookProcessingCommandValidator webhookValidator = new();
        webhookValidator.Validate(new BeginWebhookProcessingCommand(
            new PaymentWebhookRequest("", "", "", Guid.Empty, Guid.Empty, -1m, "", null)))
            .IsValid.Should().BeFalse();

        RecordRefundCommandValidator refundValidator = new();
        refundValidator.Validate(new RecordRefundCommand(Guid.Empty, new string('a', 300)))
            .IsValid.Should().BeFalse();

        GetPaymentByIdQueryValidator byIdValidator = new();
        byIdValidator.Validate(new GetPaymentByIdQuery(Guid.Empty)).IsValid.Should().BeFalse();
    }
}
