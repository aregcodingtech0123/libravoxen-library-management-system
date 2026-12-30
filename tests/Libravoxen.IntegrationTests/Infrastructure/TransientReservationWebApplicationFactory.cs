using Libravoxen.Application.Common.Exceptions;
using Libravoxen.Application.Common.Pagination;
using Libravoxen.Application.Reservations;
using Libravoxen.Application.Reservations.Dtos;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Libravoxen.IntegrationTests.Infrastructure;

/// <summary>
/// Replaces <see cref="IReservationService"/> so create returns <see cref="TransientPersistenceException"/> after auth/CSRF.
/// </summary>
public class TransientReservationWebApplicationFactory : LibravoxenWebApplicationFactory
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<IReservationService>();
            services.AddScoped<IReservationService, TransientFailingReservationService>();
        });
    }

    private sealed class TransientFailingReservationService : IReservationService
    {
        public Task<ReservationDto> CreateAsync(
            CreateStaffReservationRequest request,
            Guid staffUserId,
            CancellationToken cancellationToken = default) =>
            throw new TransientPersistenceException("The database is temporarily busy.");

        public Task<ReservationDto> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
            throw new NotImplementedException();

        public Task<PagedResult<ReservationDto>> ListAsync(
            ReservationListFilter filter,
            int page,
            int pageSize,
            CancellationToken cancellationToken = default) =>
            throw new NotImplementedException();

        public Task<ReservationDto> CancelAsync(
            Guid reservationId,
            CancelReservationRequest request,
            Guid staffUserId,
            CancellationToken cancellationToken = default) =>
            throw new NotImplementedException();

        public Task<ExpirySweepResultDto> ExpireOverdueAsync(
            Guid staffUserId,
            CancellationToken cancellationToken = default) =>
            throw new NotImplementedException();
    }
}
