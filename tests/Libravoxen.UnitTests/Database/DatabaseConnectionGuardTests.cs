using Libravoxen.Infrastructure.Database;
using Libravoxen.Infrastructure.Options;
using Libravoxen.Infrastructure.Qa;

namespace Libravoxen.UnitTests.Database;

public class DatabaseConnectionGuardTests
{
    private const string DevelopmentSql =
        "Server=.;Database=LibravoxenDb;Trusted_Connection=True;TrustServerCertificate=True";

    private const string QaSql =
        "Server=.;Database=LibravoxenQaDb;Trusted_Connection=True;TrustServerCertificate=True";

    [Fact]
    public void EnsureQaSqlServer_RejectsDevelopmentCatalog()
    {
        var options = new DatabaseOptions { Provider = DatabaseOptions.SqlServerProvider };
        var exception = Assert.Throws<InvalidOperationException>(() =>
            DatabaseConnectionGuard.EnsureQaConnectionIsolated(
                DevelopmentSql,
                options,
                apiContentRootPath: "."));

        Assert.Contains(LibravoxenDatabaseNames.DevelopmentSqlServerCatalog, exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void EnsureQaSqlServer_AcceptsQaCatalog()
    {
        var options = new DatabaseOptions { Provider = DatabaseOptions.SqlServerProvider };
        var exception = Record.Exception(() =>
            DatabaseConnectionGuard.EnsureQaConnectionIsolated(
                QaSql,
                options,
                apiContentRootPath: "."));

        Assert.Null(exception);
    }

    [Fact]
    public void EnsureDevelopmentSqlServer_RejectsQaCatalog()
    {
        var options = new DatabaseOptions { Provider = DatabaseOptions.SqlServerProvider };
        var exception = Assert.Throws<InvalidOperationException>(() =>
            DatabaseConnectionGuard.EnsureDevelopmentConnectionIsolated(
                QaSql,
                options,
                apiContentRootPath: "."));

        Assert.Contains(LibravoxenDatabaseNames.QaSqlServerCatalog, exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void EnsureDevelopmentSqlServer_AcceptsDevelopmentCatalog()
    {
        var options = new DatabaseOptions { Provider = DatabaseOptions.SqlServerProvider };
        var exception = Record.Exception(() =>
            DatabaseConnectionGuard.EnsureDevelopmentConnectionIsolated(
                DevelopmentSql,
                options,
                apiContentRootPath: "."));

        Assert.Null(exception);
    }

    [Fact]
    public void EnsureDevelopmentSqlite_RejectsDedicatedQaPath()
    {
        var apiRoot = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "api-dev-guard"));
        var qaPath = QaDatabasePaths.GetDefaultQaDatabasePath();
        var options = new DatabaseOptions { Provider = DatabaseOptions.SqliteProvider };

        var exception = Assert.Throws<InvalidOperationException>(() =>
            DatabaseConnectionGuard.EnsureDevelopmentConnectionIsolated(
                $"Data Source={qaPath}",
                options,
                apiRoot));

        Assert.Contains("QA", exception.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void TryGetSqlServerCatalog_ReturnsDatabaseName()
    {
        var catalog = DatabaseConnectionGuard.TryGetSqlServerCatalog(DevelopmentSql);
        Assert.Equal(LibravoxenDatabaseNames.DevelopmentSqlServerCatalog, catalog);
    }

    [Fact]
    public void EnsureIntegrationTestSqlServer_AcceptsPrefixedCatalog()
    {
        var connection =
            "Server=.\\SQLEXPRESS;Database=LibravoxenIntegrationTests_abcd;Trusted_Connection=True;TrustServerCertificate=True";
        var exception = Record.Exception(() =>
            DatabaseConnectionGuard.EnsureIntegrationTestSqlServerCatalog(connection));

        Assert.Null(exception);
    }

    [Fact]
    public void EnsureIntegrationTestSqlServer_RejectsDevelopmentCatalog()
    {
        var exception = Assert.Throws<InvalidOperationException>(() =>
            DatabaseConnectionGuard.EnsureIntegrationTestSqlServerCatalog(DevelopmentSql));

        Assert.Contains(LibravoxenDatabaseNames.DevelopmentSqlServerCatalog, exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void EnsureIntegrationTestSqlite_AcceptsTempDatabasePath()
    {
        var tempDb = Path.Combine(Path.GetTempPath(), $"libravoxen-guard-{Guid.NewGuid():N}.db");
        var exception = Record.Exception(() =>
            DatabaseConnectionGuard.EnsureIntegrationTestSqliteDataSource(
                $"Data Source={tempDb}",
                apiContentRootPath: Path.GetTempPath()));

        Assert.Null(exception);
    }

    [Fact]
    public void EnsureIntegrationTestSqlite_RejectsDevelopmentDatabasePath()
    {
        var apiRoot = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "api-integration-guard"));
        var developmentPath = QaDatabasePaths.GetDevelopmentDatabasePath(apiRoot);

        var exception = Assert.Throws<InvalidOperationException>(() =>
            DatabaseConnectionGuard.EnsureIntegrationTestSqliteDataSource(
                $"Data Source={developmentPath}",
                apiRoot));

        Assert.Contains("development SQLite", exception.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void EnsureIntegrationTestSqlite_RejectsSqlServerConnectionString()
    {
        var exception = Assert.Throws<InvalidOperationException>(() =>
            DatabaseConnectionGuard.EnsureIntegrationTestSqliteDataSource(
                DevelopmentSql,
                apiContentRootPath: "."));

        Assert.Contains("SQL Server", exception.Message, StringComparison.OrdinalIgnoreCase);
    }
}