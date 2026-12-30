using Libravoxen.Application.Reservations;
using Libravoxen.Infrastructure.Database;
using Libravoxen.Infrastructure.Options;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Libravoxen.IntegrationTests.Infrastructure;

public class SqliteReservationWebApplicationFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    public ReservationMemberLimitGate Gate { get; } = new();

    public string DatabasePath { get; } =
        Path.Combine(Path.GetTempPath(), $"LibravoxenM10Sqlite_{Guid.NewGuid():N}.db");

    public string ConnectionString =>
        $"Data Source={DatabasePath};Foreign Keys=True;Cache=Shared;Pooling=True";

    public Task InitializeAsync()
    {
        DatabaseConnectionGuard.EnsureIntegrationTestSqliteDataSource(
            ConnectionString,
            Path.GetTempPath());
        return Task.CompletedTask;
    }

    async Task IAsyncLifetime.DisposeAsync()
    {
        await base.DisposeAsync();
        try
        {
            if (File.Exists(DatabasePath))
            {
                File.Delete(DatabasePath);
            }
        }
        catch (IOException)
        {
            // Best-effort disposable file cleanup.
        }
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment(LibravoxenIntegrationTestEnvironment.Name);
        builder.UseSetting($"{DatabaseOptions.SectionName}:{nameof(DatabaseOptions.Provider)}", DatabaseOptions.SqliteProvider);
        builder.UseSetting("Database:Provider", DatabaseOptions.SqliteProvider);
        builder.UseSetting("ConnectionStrings:DefaultConnection", ConnectionString);
        builder.UseSetting("BootstrapAdmin:Email", TestAuthCredentials.BootstrapAdminEmail);
        builder.UseSetting("BootstrapAdmin:Password", TestAuthCredentials.BootstrapAdminPassword);
        builder.UseSetting("BootstrapAdmin:DisplayName", TestAuthCredentials.BootstrapAdminDisplayName);

        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<IReservationCreateGate>();
            services.AddSingleton<IReservationCreateGate>(Gate);
        });
    }
}
