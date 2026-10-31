using Npgsql;

namespace TicketFlashSale.Modules.Payments.Services;

internal static class PostgresErrors
{
    private const string UniqueViolation = "23505";

    public static bool IsUniqueViolation(Exception exception)
    {
        for (Exception? current = exception; current is not null; current = current.InnerException)
        {
            if (current is PostgresException { SqlState: UniqueViolation })
            {
                return true;
            }
        }

        return false;
    }
}
