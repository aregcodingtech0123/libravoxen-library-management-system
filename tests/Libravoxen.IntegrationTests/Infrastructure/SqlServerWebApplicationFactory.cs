using Libravoxen.Infrastructure.Database;
using Libravoxen.Infrastructure.Options;
using Microsoft.AspNetCore.Hosting;

namespace Libravoxen.IntegrationTests.Infrastructure;

public class SqlServerWebApplicationFactory : LibravoxenWebApplicationFactory, IAsyncLifetime
{
    public string DatabaseName { get; } =
        $"{DatabaseConnectionGuard.IntegrationTestSqlServerCatalogPrefix}_{Guid.NewGuid():N}";

    public string ConnectionString { get; private set; } = string.Empty;

    protected override string SqlitePath { get; } = Path.Combine(
        Path.GetTempPath(),
        $"libravoxen-sqlserver-unused-{Guid.NewGuid():N}.db");

    public async Task InitializeAsync()
    {
        SqlServerTestDatabase.EnsureSqlServerAvailableOrThrow();
        await SqlServerTestDatabase.EnsureDatabaseExistsAsync(DatabaseName);
        ConnectionString = SqlServerTestDatabase.CreateConnectionString(DatabaseName);
        SqlServerTestDatabase.EnsureAllowedTestDatabaseName(ConnectionString);
    }

    async Task IAsyncLifetime.DisposeAsync()
    {
        await base.DisposeAsync();
        await SqlServerTestDatabase.DropDatabaseAsync(DatabaseName);
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment(LibravoxenIntegrationTestEnvironment.Name);
        builder.UseSetting("Database:Provider", DatabaseOptions.SqlServerProvider);
        builder.UseSetting("ConnectionStrings:DefaultConnection", ConnectionString);
        ConfigureBootstrapAdmin(builder);
    }
}