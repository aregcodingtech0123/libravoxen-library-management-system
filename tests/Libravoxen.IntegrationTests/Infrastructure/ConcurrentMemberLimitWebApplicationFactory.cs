using Libravoxen.Application.Loans;
using Libravoxen.Infrastructure.Persistence;
using Libravoxen.Infrastructure.Repositories;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Libravoxen.IntegrationTests.Infrastructure;

public class ConcurrentMemberLimitWebApplicationFactory : LibravoxenWebApplicationFactory
{
    public MemberActiveLoanCountGate Gate { get; } = new();

    protected override string SqlitePath { get; } = Path.Combine(
        Path.GetTempPath(),
        $"libravoxen-concurrent-member-limit-{Guid.NewGuid():N}.db");

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        builder.UseSetting(
            "ConnectionStrings:DefaultConnection",
            $"Data Source={SqlitePath};Default Timeout=30");
        ConfigureBootstrapAdmin(builder);

        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<ILoanRepository>();
            services.AddSingleton(Gate);
            services.AddScoped<ILoanRepository>(sp =>
            {
                var dbContext = sp.GetRequiredService<LibravoxenDbContext>();
                var inner = new LoanRepository(dbContext);
                return new MemberLimitGatedLoanRepository(inner, sp.GetRequiredService<MemberActiveLoanCountGate>());
            });
        });
    }
}