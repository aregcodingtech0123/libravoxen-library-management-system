using Microsoft.Data.SqlClient;
using Microsoft.Data.Sqlite;

namespace Libravoxen.Infrastructure.Persistence;

/// <summary>
/// Detects a first-row <c>BookReservationCounters.BookId</c> primary-key race only.
/// Other unique violations are not retryable initialization races.
/// </summary>
internal static class ReservationCounterInitRace
{
    internal const string TableName = "BookReservationCounters";
    internal const string PrimaryKeyName = "PK_BookReservationCounters";

    public static bool IsMatch(Exception exception)
    {
        for (var current = exception; current is not null; current = current.InnerException)
        {
            if (current is SqlException sql
                && (sql.Number == 2627 || sql.Number == 2601)
                && IsCounterPrimaryKeyMessage(sql.Message))
            {
                return true;
            }

            if (current is SqliteException sqlite
                && (int)sqlite.SqliteErrorCode == 19
                && IsCounterPrimaryKeyMessage(sqlite.Message))
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsCounterPrimaryKeyMessage(string message)
    {
        if (message.Contains(PrimaryKeyName, StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        var mentionsTable = message.Contains(TableName, StringComparison.OrdinalIgnoreCase);
        if (!mentionsTable)
        {
            return false;
        }

        return message.Contains("PRIMARY KEY", StringComparison.OrdinalIgnoreCase)
            || (message.Contains("BookId", StringComparison.OrdinalIgnoreCase)
                && (message.Contains("UNIQUE", StringComparison.OrdinalIgnoreCase)
                    || message.Contains("duplicate", StringComparison.OrdinalIgnoreCase)
                    || message.Contains("constraint", StringComparison.OrdinalIgnoreCase)));
    }
}
