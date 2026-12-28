using Libravoxen.Infrastructure.Options;
using Libravoxen.Infrastructure.Qa;
using Microsoft.Data.SqlClient;

namespace Libravoxen.Infrastructure.Database;

public static class DatabaseConnectionGuard
{
    public static void EnsureDevelopmentConnectionIsolated(
        string connectionString,
        DatabaseOptions databaseOptions,
        string apiContentRootPath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(connectionString);
        ArgumentNullException.ThrowIfNull(databaseOptions);
        ArgumentException.ThrowIfNullOrWhiteSpace(apiContentRootPath);

        if (databaseOptions.UsesSqlServer())
        {
            EnsureDevelopmentSqlServerCatalog(connectionString);
            return;
        }

        EnsureDevelopmentSqliteDataSource(connectionString, apiContentRootPath);
    }

    public static void EnsureQaConnectionIsolated(
        string connectionString,
        DatabaseOptions databaseOptions,
        string apiContentRootPath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(connectionString);
        ArgumentNullException.ThrowIfNull(databaseOptions);
        ArgumentException.ThrowIfNullOrWhiteSpace(apiContentRootPath);

        if (databaseOptions.UsesSqlServer())
        {
            EnsureQaSqlServerCatalog(connectionString);
            return;
        }

        EnsureQaSqliteDataSource(connectionString, apiContentRootPath);
    }

    public static void EnsureIntegrationTestSqlServerCatalog(string connectionString)
    {
        var catalog = TryGetSqlServerCatalog(connectionString)
            ?? throw new InvalidOperationException(
                "Integration test SQL Server connection string must specify a database (Initial Catalog).");

        if (string.Equals(catalog, LibravoxenDatabaseNames.DevelopmentSqlServerCatalog, StringComparison.OrdinalIgnoreCase)
            || string.Equals(catalog, LibravoxenDatabaseNames.QaSqlServerCatalog, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(
                "Integration test startup refused: the configured database is a protected Libravoxen catalog '" +
                catalog + "'.");
        }

        if (!catalog.StartsWith(IntegrationTestSqlServerCatalogPrefix, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(
                "Integration test startup refused: the SQL Server database name must start with '" +
                IntegrationTestSqlServerCatalogPrefix + "'. " +
                $"Resolved catalog: {catalog}.");
        }
    }

    public const string IntegrationTestSqlServerCatalogPrefix = "LibravoxenIntegrationTests";

    public static void EnsureIntegrationTestSqliteDataSource(string connectionString, string apiContentRootPath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(connectionString);
        ArgumentException.ThrowIfNullOrWhiteSpace(apiContentRootPath);

        var sqlServerCatalog = TryGetSqlServerCatalog(connectionString);
        if (sqlServerCatalog is not null)
        {
            throw new InvalidOperationException(
                "Integration test startup refused: SQLite integration tests must not use a SQL Server connection string. " +
                $"Resolved catalog: {sqlServerCatalog}.");
        }

        var resolved = QaDatabasePaths.ResolveSqliteDataSourcePath(connectionString);
        var qaPath = QaDatabasePaths.GetDefaultQaDatabasePath();
        if (string.Equals(resolved, qaPath, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(
                "Integration test startup refused: the configured database is the dedicated QA SQLite database. " +
                $"Resolved path: {resolved}");
        }

        var developmentPath = QaDatabasePaths.GetDevelopmentDatabasePath(apiContentRootPath);
        if (string.Equals(resolved, developmentPath, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(
                "Integration test startup refused: the configured database is the normal development SQLite database. " +
                $"Resolved path: {resolved}");
        }
    }

    public static string? TryGetSqlServerCatalog(string connectionString)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(connectionString);

        try
        {
            var builder = new SqlConnectionStringBuilder(connectionString);
            return string.IsNullOrWhiteSpace(builder.InitialCatalog) ? null : builder.InitialCatalog.Trim();
        }
        catch (ArgumentException)
        {
            return null;
        }
    }

    private static void EnsureDevelopmentSqlServerCatalog(string connectionString)
    {
        var catalog = TryGetSqlServerCatalog(connectionString)
            ?? throw new InvalidOperationException(
                "Development SQL Server connection string must specify a database (Initial Catalog).");

        if (string.Equals(catalog, LibravoxenDatabaseNames.QaSqlServerCatalog, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(
                "Development startup refused: the configured database is the QA SQL Server database '" +
                LibravoxenDatabaseNames.QaSqlServerCatalog + "'.");
        }

        if (!string.Equals(catalog, LibravoxenDatabaseNames.DevelopmentSqlServerCatalog, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(
                "Development startup refused: the SQL Server database must be '" +
                LibravoxenDatabaseNames.DevelopmentSqlServerCatalog + "'. " +
                $"Resolved catalog: {catalog}.");
        }
    }

    private static void EnsureQaSqlServerCatalog(string connectionString)
    {
        var catalog = TryGetSqlServerCatalog(connectionString)
            ?? throw new InvalidOperationException(
                "QA SQL Server connection string must specify a database (Initial Catalog).");

        if (string.Equals(catalog, LibravoxenDatabaseNames.DevelopmentSqlServerCatalog, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(
                "QA startup refused: the configured database is the normal development SQL Server database '" +
                LibravoxenDatabaseNames.DevelopmentSqlServerCatalog + "'.");
        }

        if (!string.Equals(catalog, LibravoxenDatabaseNames.QaSqlServerCatalog, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(
                "QA startup refused: the SQL Server database must be '" +
                LibravoxenDatabaseNames.QaSqlServerCatalog + "'. " +
                $"Resolved catalog: {catalog}.");
        }
    }

    private static void EnsureDevelopmentSqliteDataSource(string connectionString, string apiContentRootPath)
    {
        var resolved = QaDatabasePaths.ResolveSqliteDataSourcePath(connectionString);
        var qaPath = QaDatabasePaths.GetDefaultQaDatabasePath();

        if (string.Equals(resolved, qaPath, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(
                "Development startup refused: the configured database is the dedicated QA SQLite database. " +
                $"Resolved path: {resolved}");
        }

        if (string.Equals(
                Path.GetFileName(resolved),
                QaDatabasePaths.QaDatabaseFileName,
                StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(
                "Development startup refused: SQLite development must not use the QA database file '" +
                QaDatabasePaths.QaDatabaseFileName + "'. " +
                $"Resolved path: {resolved}");
        }
    }

    private static void EnsureQaSqliteDataSource(string connectionString, string apiContentRootPath)
    {
        var resolved = QaDatabasePaths.ResolveSqliteDataSourcePath(connectionString);
        var developmentPath = QaDatabasePaths.GetDevelopmentDatabasePath(apiContentRootPath);

        if (string.Equals(resolved, developmentPath, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(
                "QA startup refused: the configured database is the normal development database. " +
                $"Resolved path: {resolved}");
        }

        if (!string.Equals(
                Path.GetFileName(resolved),
                QaDatabasePaths.QaDatabaseFileName,
                StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(
                "QA startup refused: the database file must be '" + QaDatabasePaths.QaDatabaseFileName + "'. " +
                $"Resolved path: {resolved}");
        }

        var expectedDirectory = Path.GetFullPath(QaDatabasePaths.GetDefaultQaDatabaseDirectory());
        var resolvedDirectory = Path.GetFullPath(Path.GetDirectoryName(resolved)!);
        if (!string.Equals(resolvedDirectory, expectedDirectory, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(
                "QA startup refused: the QA database must be located under the dedicated local QA data directory. " +
                $"Expected directory: {expectedDirectory}. Resolved: {resolvedDirectory}.");
        }
    }
}