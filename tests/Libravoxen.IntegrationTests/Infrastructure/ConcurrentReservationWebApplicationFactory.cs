using Libravoxen.Application.Reservations;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Libravoxen.IntegrationTests.Infrastructure;

public class ConcurrentReservationWebApplicationFactory : LibravoxenWebApplicationFactory
{
    public ReservationMemberLimitGate Gate { get; } = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);

        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<IReservationCreateGate>();
            services.AddSingleton<IReservationCreateGate>(Gate);
        });
    }
}
