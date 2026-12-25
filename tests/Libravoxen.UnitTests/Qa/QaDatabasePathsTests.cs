using Libravoxen.Infrastructure.Qa;

namespace Libravoxen.UnitTests.Qa;

public class QaDatabasePathsTests
{
    [Fact]
    public void DefaultQaDatabase_IsOutsideApiContentRoot()
    {
        var apiRoot = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "api-content-root"));
        var qaPath = QaDatabasePaths.GetDefaultQaDatabasePath();
        var developmentPath = QaDatabasePaths.GetDevelopmentDatabasePath(apiRoot);

        Assert.NotEqual(
            developmentPath,
            qaPath,
            StringComparer.OrdinalIgnoreCase);
        Assert.Equal(QaDatabasePaths.QaDatabaseFileName, Path.GetFileName(qaPath));
    }

    [Fact]
    public void EnsureQaConnectionIsolated_RejectsDevelopmentDatabasePath()
    {
        var apiRoot = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "api-sandbox"));
        var developmentPath = QaDatabasePaths.GetDevelopmentDatabasePath(apiRoot);
        var connectionString = $"Data Source={developmentPath}";

        var exception = Assert.Throws<InvalidOperationException>(() =>
            QaDatabasePaths.EnsureQaConnectionIsolated(connectionString, apiRoot));

        Assert.Contains("normal development database", exception.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void EnsureQaConnectionIsolated_AcceptsDedicatedQaPath()
    {
        var apiRoot = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "api-sandbox"));
        var qaPath = QaDatabasePaths.GetDefaultQaDatabasePath();
        var connectionString = $"Data Source={qaPath}";

        var exception = Record.Exception(() =>
            QaDatabasePaths.EnsureQaConnectionIsolated(connectionString, apiRoot));

        Assert.Null(exception);
    }

    [Fact]
    public void EnsureQaConnectionIsolated_RejectsWrongDirectory()
    {
        var apiRoot = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "api-sandbox"));
        var wrongDirectory = Path.Combine(Path.GetTempPath(), "libravoxen-qa-wrong");
        var wrongPath = Path.Combine(wrongDirectory, QaDatabasePaths.QaDatabaseFileName);
        var connectionString = $"Data Source={wrongPath}";

        var exception = Assert.Throws<InvalidOperationException>(() =>
            QaDatabasePaths.EnsureQaConnectionIsolated(connectionString, apiRoot));

        Assert.Contains("dedicated local QA data directory", exception.Message, StringComparison.OrdinalIgnoreCase);
    }
}