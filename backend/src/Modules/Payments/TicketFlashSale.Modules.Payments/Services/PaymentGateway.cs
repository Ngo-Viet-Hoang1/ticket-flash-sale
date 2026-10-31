using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Options;
using TicketFlashSale.Modules.Payments.Contracts;
using TicketFlashSale.Modules.Payments.Options;

namespace TicketFlashSale.Modules.Payments.Services;

internal sealed record GatewaySession(string ProviderTransactionId);

internal sealed record GatewayRefundResult(string ProviderRefundId);

internal interface IPaymentGateway : IWebhookSignatureVerifier
{
    string Provider { get; }

    Task<GatewaySession> CreateSessionAsync(
        Guid orderId,
        decimal amount,
        string currency,
        CancellationToken ct);

    Task<GatewayRefundResult> RefundAsync(
        string? providerTransactionId,
        decimal amount,
        string currency,
        string reason,
        CancellationToken ct);
}

internal sealed class MockPayGateway(IOptions<PaymentsOptions> options) : IPaymentGateway
{
    private readonly HmacWebhookSignatureVerifier _verifier = new(options.Value.WebhookSecret);

    public string Provider => PaymentsOptions.MockPayProvider;

    public Task<GatewaySession> CreateSessionAsync(
        Guid orderId,
        decimal amount,
        string currency,
        CancellationToken ct) =>
        Task.FromResult(new GatewaySession($"mock_txn_{Guid.CreateVersion7():N}"));

    public bool VerifyWebhookSignature(ReadOnlySpan<byte> rawBody, string? signatureHeader) =>
        _verifier.Verify(rawBody, signatureHeader);

    public Task<GatewayRefundResult> RefundAsync(
        string? providerTransactionId,
        decimal amount,
        string currency,
        string reason,
        CancellationToken ct) =>
        Task.FromResult(new GatewayRefundResult($"mock_refund_{Guid.CreateVersion7():N}"));
}

internal sealed class HmacWebhookSignatureVerifier(string secret)
{
    public const string SignaturePrefix = "sha256=";

    public static string ComputeSignatureHeader(string secret, ReadOnlySpan<byte> rawBody)
    {
        byte[] hash = HMACSHA256.HashData(Encoding.UTF8.GetBytes(secret), rawBody);
        return SignaturePrefix + Convert.ToHexStringLower(hash);
    }

    public bool Verify(ReadOnlySpan<byte> rawBody, string? signatureHeader)
    {
        if (string.IsNullOrWhiteSpace(signatureHeader)
            || !signatureHeader.StartsWith(SignaturePrefix, StringComparison.Ordinal))
        {
            return false;
        }

        byte[] expected = Encoding.ASCII.GetBytes(ComputeSignatureHeader(secret, rawBody));
        byte[] actual = Encoding.ASCII.GetBytes(signatureHeader.ToLowerInvariant());
        return CryptographicOperations.FixedTimeEquals(expected, actual);
    }
}
