using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;

namespace Libravoxen.IntegrationTests.Infrastructure;

public class LibravoxenWebApplicationFactory : WebApplicationFactory<Program>
{
    protected virtual string SqlitePath { get; } = Path.Combine(
        Path.GetTempPath(),
        $"libravoxen-tests-{Guid.NewGuid():N}.db");

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        builder.UseSetting("ConnectionStrings:DefaultConnection", $"Data Source={SqlitePath}");
        ConfigureBootstrapAdmin(builder);
    }

    protected static void ConfigureBootstrapAdmin(IWebHostBuilder builder)
    {
        builder.UseSetting("BootstrapAdmin:Email", TestAuthCredentials.BootstrapAdminEmail);
        builder.UseSetting("BootstrapAdmin:Password", TestAuthCredentials.BootstrapAdminPassword);
        builder.UseSetting("BootstrapAdmin:DisplayName", TestAuthCredentials.BootstrapAdminDisplayName);
    }
}