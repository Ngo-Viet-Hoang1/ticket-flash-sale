using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Options;
using TicketFlashSale.Modules.Booking.Options;

namespace TicketFlashSale.Modules.Booking.Services;

/// <summary>
/// Signs and verifies tamper-evident QR payloads (<c>v1.{ticketId}.{ticketCode}.{hmacSha256}</c>) for gate check-in.
/// </summary>
internal sealed class TicketQrSigner(IOptions<BookingOptions> options)
{
    private const string Version = "v1";

    public string Sign(Guid ticketId, string ticketCode, Guid eventId, Guid eventSeatId) =>
        $"{Version}.{ticketId:N}.{ticketCode}.{ComputeSignature(ticketId, ticketCode, eventId, eventSeatId)}";

    public bool Verify(string qrPayload, Guid eventId, Guid eventSeatId)
    {
        string[] parts = qrPayload.Split('.');
        if (parts.Length != 4
            || parts[0] != Version
            || !Guid.TryParseExact(parts[1], "N", out Guid ticketId))
        {
            return false;
        }

        byte[] expected = Encoding.ASCII.GetBytes(ComputeSignature(ticketId, parts[2], eventId, eventSeatId));
        byte[] actual = Encoding.ASCII.GetBytes(parts[3]);
        return CryptographicOperations.FixedTimeEquals(expected, actual);
    }

    private string ComputeSignature(Guid ticketId, string ticketCode, Guid eventId, Guid eventSeatId)
    {
        byte[] key = Encoding.UTF8.GetBytes(options.Value.TicketSigningKey);
        byte[] data = Encoding.UTF8.GetBytes($"{Version}.{ticketId:N}.{ticketCode}.{eventId:N}.{eventSeatId:N}");
        return Base64Url.EncodeToString(HMACSHA256.HashData(key, data));
    }
}
