using Libravoxen.Infrastructure.Database;
using Libravoxen.Infrastructure.Options;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace Libravoxen.IntegrationTests.Infrastructure;

public class LibravoxenWebApplicationFactory : WebApplicationFactory<Program>
{
    protected virtual string SqlitePath { get; } = Path.Combine(
        Path.GetTempPath(),
        $"libravoxen-tests-{Guid.NewGuid():N}.db");

    protected virtual string BuildSqliteConnectionString() => $"Data Source={SqlitePath}";

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment(LibravoxenIntegrationTestEnvironment.Name);
        builder.UseSetting($"{DatabaseOptions.SectionName}:{nameof(DatabaseOptions.Provider)}", DatabaseOptions.SqliteProvider);
        builder.UseSetting("Database:Provider", DatabaseOptions.SqliteProvider);
        builder.UseSetting("ConnectionStrings:DefaultConnection", BuildSqliteConnectionString());
        ConfigureBootstrapAdmin(builder);
    }

    protected static void ConfigureBootstrapAdmin(IWebHostBuilder builder)
    {
        builder.UseSetting("BootstrapAdmin:Email", TestAuthCredentials.BootstrapAdminEmail);
        builder.UseSetting("BootstrapAdmin:Password", TestAuthCredentials.BootstrapAdminPassword);
        builder.UseSetting("BootstrapAdmin:DisplayName", TestAuthCredentials.BootstrapAdminDisplayName);
    }
}