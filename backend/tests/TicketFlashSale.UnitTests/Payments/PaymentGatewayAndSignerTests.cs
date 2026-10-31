using System.Text;
using Microsoft.Extensions.Options;
using TicketFlashSale.Modules.Payments.Options;
using TicketFlashSale.Modules.Payments.Services;

namespace TicketFlashSale.UnitTests.Payments;

public class PaymentGatewayAndSignerTests
{
    private const string Secret = "unit-test-webhook-secret-key-at-least-32-chars!";

    [Fact]
    public void HmacWebhookSignatureVerifier_ValidSignature_ShouldReturnTrue()
    {
        HmacWebhookSignatureVerifier verifier = new(Secret);
        byte[] body = Encoding.UTF8.GetBytes("""{"eventType":"payment.succeeded","amount":100}""");
        string header = HmacWebhookSignatureVerifier.ComputeSignatureHeader(Secret, body);

        verifier.Verify(body, header).Should().BeTrue();
    }

    [Fact]
    public void HmacWebhookSignatureVerifier_TamperedBodyOrWrongHeader_ShouldReturnFalse()
    {
        HmacWebhookSignatureVerifier verifier = new(Secret);
        byte[] body = Encoding.UTF8.GetBytes("""{"eventType":"payment.succeeded","amount":100}""");
        string header = HmacWebhookSignatureVerifier.ComputeSignatureHeader(Secret, body);

        byte[] tampered = [.. body];
        tampered[^2] = (byte)'1'; // 100 -> 101

        verifier.Verify(tampered, header).Should().BeFalse();
        verifier.Verify(body, header.Replace("sha256=", "", StringComparison.Ordinal)).Should().BeFalse();
        verifier.Verify(body, "sha256=deadbeef").Should().BeFalse();
        verifier.Verify(body, null).Should().BeFalse();
        verifier.Verify(body, "").Should().BeFalse();
    }

    [Fact]
    public async Task MockPayGateway_CreateVerifyRefund_ShouldWork()
    {
        IOptions<PaymentsOptions> options = Microsoft.Extensions.Options.Options.Create(new PaymentsOptions
        {
            Provider = PaymentsOptions.MockPayProvider,
            WebhookSecret = Secret,
            EnableMockSimulation = true
        });
        MockPayGateway gateway = new(options);

        GatewaySession session = await gateway.CreateSessionAsync(Guid.CreateVersion7(), 50m, "USD", CancellationToken.None);
        session.ProviderTransactionId.Should().StartWith("mock_txn_");

        byte[] body = Encoding.UTF8.GetBytes("""{"ok":true}""");
        string sig = HmacWebhookSignatureVerifier.ComputeSignatureHeader(Secret, body);
        gateway.VerifyWebhookSignature(body, sig).Should().BeTrue();

        GatewayRefundResult refund = await gateway.RefundAsync(
            session.ProviderTransactionId, 50m, "USD", "Late webhook", CancellationToken.None);
        refund.ProviderRefundId.Should().StartWith("mock_refund_");
    }
}
