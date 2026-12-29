namespace Libravoxen.Infrastructure.Persistence;

internal static class SqliteConnectionStringExtensions
{
    internal static string EnsureForeignKeysEnabled(string connectionString)
    {
        if (connectionString.Contains("Foreign Keys=", StringComparison.OrdinalIgnoreCase))
        {
            return connectionString;
        }

        return connectionString.TrimEnd(';') + ";Foreign Keys=True";
    }
}