using Libravoxen.Infrastructure.Database;
using Libravoxen.Infrastructure.Options;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace Libravoxen.IntegrationTests.Infrastructure;

/// <summary>
/// Integration test host using an isolated SQL Server database (TM2).
/// Requires a reachable SQL Server instance (see SqlServerTestDatabase).
/// </summary>
public class LibravoxenWebApplicationFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    public string DatabaseName { get; } =
        $"{DatabaseConnectionGuard.IntegrationTestSqlServerCatalogPrefix}_{Guid.NewGuid():N}";

    public string ConnectionString { get; private set; } = string.Empty;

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
        builder.UseSetting($"{DatabaseOptions.SectionName}:{nameof(DatabaseOptions.Provider)}", DatabaseOptions.SqlServerProvider);
        builder.UseSetting("Database:Provider", DatabaseOptions.SqlServerProvider);
        builder.UseSetting("ConnectionStrings:DefaultConnection", ConnectionString);
        ConfigureBootstrapAdmin(builder);
    }

    protected static void ConfigureBootstrapAdmin(IWebHostBuilder builder)
    {
        builder.UseSetting("BootstrapAdmin:Email", TestAuthCredentials.BootstrapAdminEmail);
        builder.UseSetting("BootstrapAdmin:Password", TestAuthCredentials.BootstrapAdminPassword);
        builder.UseSetting("BootstrapAdmin:DisplayName", TestAuthCredentials.BootstrapAdminDisplayName);
    }

    /// <summary>
    /// Creates a factory after <see cref="InitializeAsync"/> (for tests that do not use <see cref="IClassFixture{T}"/>).
    /// </summary>
    public static async Task<LibravoxenWebApplicationFactory> CreateAsync()
    {
        var factory = new LibravoxenWebApplicationFactory();
        await factory.InitializeAsync();
        return factory;
    }
}