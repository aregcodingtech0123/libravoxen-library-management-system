using Libravoxen.Application.Reservations;
using Libravoxen.Infrastructure.Repositories;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Libravoxen.IntegrationTests.Infrastructure;

public class ConcurrentReservationPromotionWebApplicationFactory : LibravoxenWebApplicationFactory
{
    public ReservationPromotionConcurrencyGate PromotionGate { get; } = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);

        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<IReservationRepository>();
            services.AddScoped<ReservationRepository>();
            services.AddScoped<IReservationRepository>(sp => new GatedReservationRepository(
                sp.GetRequiredService<ReservationRepository>(),
                sp.GetRequiredService<ReservationPromotionConcurrencyGate>()));
            services.AddSingleton(PromotionGate);
        });
    }
}