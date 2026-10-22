using System.Security.Cryptography;

namespace TicketFlashSale.Modules.Booking.Features.CreateOrder;

internal static class AdvisoryLockKeyGenerator
{
    public static long ForEventUser(Guid eventId, Guid userId)
    {
        Span<byte> input = stackalloc byte[32];
        eventId.TryWriteBytes(input[..16]);
        userId.TryWriteBytes(input[16..]);

        Span<byte> hash = stackalloc byte[32];
        SHA256.HashData(input, hash);

        return BitConverter.ToInt64(hash);
    }
}
