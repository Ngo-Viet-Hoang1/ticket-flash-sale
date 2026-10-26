using System.Security.Cryptography;

namespace TicketFlashSale.Modules.Booking.Services;

internal static class TicketCodeGenerator
{
    public const string Alphabet = "23456789ABCDEFGHJKLMNPQRSTUVWXYZ";
    public const string Prefix = "TFS-";

    public static string Generate()
    {
        Span<char> chars = stackalloc char[Prefix.Length + 9];
        Prefix.CopyTo(chars);

        int index = Prefix.Length;
        for (int i = 0; i < 8; i++)
        {
            if (i == 4)
            {
                chars[index++] = '-';
            }

            chars[index++] = Alphabet[RandomNumberGenerator.GetInt32(Alphabet.Length)];
        }

        return new string(chars);
    }
}
