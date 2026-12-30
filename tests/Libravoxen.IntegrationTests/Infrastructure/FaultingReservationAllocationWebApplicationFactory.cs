using Libravoxen.Application.Reservations;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Libravoxen.IntegrationTests.Infrastructure;

public class FaultingReservationAllocationWebApplicationFactory : LibravoxenWebApplicationFactory
{
    public AllocationFaultGate Fault { get; } = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);

        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<IReservationAllocationService>();
            services.AddScoped<ReservationAllocationService>();
            services.AddSingleton(Fault);
            services.AddScoped<IReservationAllocationService>(sp =>
                new FaultingReservationAllocationService(
                    sp.GetRequiredService<ReservationAllocationService>(),
                    sp.GetRequiredService<AllocationFaultGate>()));
        });
    }
}
