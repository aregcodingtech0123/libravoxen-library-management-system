using Libravoxen.Infrastructure.Database;
using Libravoxen.Infrastructure.Options;

namespace Libravoxen.Infrastructure.Qa;

public static class QaDatabasePaths
{
    public const string QaEnvironmentName = "QA";

    public const string QaDatabaseFileName = "libravoxen.qa.db";

    public const string DevelopmentDatabaseFileName = "libravoxen.db";

    public static string GetDefaultQaDatabaseDirectory() =>
        Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "Libravoxen",
            "QA");

    public static string GetDefaultQaDatabasePath() =>
        Path.Combine(GetDefaultQaDatabaseDirectory(), QaDatabaseFileName);

    public static string GetDevelopmentDatabasePath(string apiContentRootPath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(apiContentRootPath);
        return Path.GetFullPath(Path.Combine(apiContentRootPath, DevelopmentDatabaseFileName));
    }

    public static string ResolveSqliteDataSourcePath(string connectionString)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(connectionString);

        const string prefix = "Data Source=";
        var start = connectionString.IndexOf(prefix, StringComparison.OrdinalIgnoreCase);
        if (start < 0)
        {
            throw new InvalidOperationException(
                "SQLite connection string must include a 'Data Source=' value.");
        }

        var dataSource = connectionString[(start + prefix.Length)..].Trim().Trim('"');
        if (string.IsNullOrWhiteSpace(dataSource))
        {
            throw new InvalidOperationException("SQLite 'Data Source' must not be empty.");
        }

        return Path.GetFullPath(dataSource);
    }

    public static void EnsureQaConnectionIsolated(string connectionString, string apiContentRootPath) =>
        DatabaseConnectionGuard.EnsureQaConnectionIsolated(
            connectionString,
            new DatabaseOptions { Provider = DatabaseOptions.SqliteProvider },
            apiContentRootPath);

    public static void EnsureQaConnectionIsolated(
        string connectionString,
        DatabaseOptions databaseOptions,
        string apiContentRootPath) =>
        DatabaseConnectionGuard.EnsureQaConnectionIsolated(
            connectionString,
            databaseOptions,
            apiContentRootPath);
}