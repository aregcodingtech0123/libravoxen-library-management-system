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

    public static void EnsureQaConnectionIsolated(string connectionString, string apiContentRootPath)
    {
        var resolved = ResolveSqliteDataSourcePath(connectionString);
        var developmentPath = GetDevelopmentDatabasePath(apiContentRootPath);

        if (string.Equals(resolved, developmentPath, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(
                "QA startup refused: the configured database is the normal development database. " +
                $"Resolved path: {resolved}");
        }

        if (!string.Equals(
                Path.GetFileName(resolved),
                QaDatabaseFileName,
                StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(
                "QA startup refused: the database file must be '" + QaDatabaseFileName + "'. " +
                $"Resolved path: {resolved}");
        }

        var expectedDirectory = Path.GetFullPath(GetDefaultQaDatabaseDirectory());
        var resolvedDirectory = Path.GetFullPath(Path.GetDirectoryName(resolved)!);
        if (!string.Equals(resolvedDirectory, expectedDirectory, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(
                "QA startup refused: the QA database must be located under the dedicated local QA data directory. " +
                $"Expected directory: {expectedDirectory}. Resolved: {resolvedDirectory}.");
        }
    }
}