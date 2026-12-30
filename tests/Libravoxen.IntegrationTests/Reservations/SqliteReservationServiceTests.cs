using Libravoxen.Application.Reservations;
using Libravoxen.Application.Reservations.Dtos;
using Libravoxen.Domain.Reservations;
using Libravoxen.Infrastructure.Persistence;
using Libravoxen.IntegrationTests.Infrastructure;
using Microsoft.Extensions.DependencyInjection;

namespace Libravoxen.IntegrationTests.Reservations;

public class SqliteReservationServiceTests : IClassFixture<SqliteReservationWebApplicationFactory>
{
    private readonly SqliteReservationWebApplicationFactory _factory;

    public SqliteReservationServiceTests(SqliteReservationWebApplicationFactory factory)
    {
        _factory = factory;
        _factory.CreateClient();
    }

    [Fact]
    public async Task CreateCancelExpire_RotateSqliteTokensAndPreserveAssignedCopy()
    {
        Guid readyId;
        Guid pendingId;
        byte[] readyToken;
        Guid copyId;
        Guid staffId;

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<LibravoxenDbContext>();
            var service = scope.ServiceProvider.GetRequiredService<IReservationService>();
            var repository = scope.ServiceProvider.GetRequiredService<IReservationRepository>();
            var seed1 = await ReservationTestSeed.SeedAsync(db, bookCount: 1);
            var seed2 = await ReservationTestSeed.SeedAsync(db, bookCount: 0);
            staffId = seed1.CreatedByUserId;
            copyId = seed1.Copies[0].Id;

            var ready = await service.CreateAsync(
                new CreateStaffReservationRequest(seed1.Member.Id, seed1.Books[0].Id),
                staffId);
            var pending = await service.CreateAsync(
                new CreateStaffReservationRequest(seed2.Member.Id, seed1.Books[0].Id),
                staffId);
            readyId = ready.Id;
            pendingId = pending.Id;
            readyToken = (await repository.GetByIdAsync(readyId))!.RowVersion.ToArray();
            Assert.Equal(ReservationStatus.ReadyForPickup, ready.Status);
            Assert.Equal(ReservationStatus.Pending, pending.Status);
        }

        using (var cancelScope = _factory.Services.CreateScope())
        {
            var service = cancelScope.ServiceProvider.GetRequiredService<IReservationService>();
            var repository = cancelScope.ServiceProvider.GetRequiredService<IReservationRepository>();
            var cancelled = await service.CancelAsync(
                readyId,
                new CancelReservationRequest("sqlite cancel"),
                staffId);
            Assert.Equal(copyId, cancelled.AssignedBookCopyId);
            var afterCancel = await repository.GetByIdAsync(readyId);
            Assert.False(readyToken.SequenceEqual(afterCancel!.RowVersion));

            var promoted = await service.GetByIdAsync(pendingId);
            Assert.Equal(ReservationStatus.ReadyForPickup, promoted.Status);
            Assert.Equal(copyId, promoted.BookCopyId);
        }

        using (var expireScope = _factory.Services.CreateScope())
        {
            var repository = expireScope.ServiceProvider.GetRequiredService<IReservationRepository>();
            var service = expireScope.ServiceProvider.GetRequiredService<IReservationService>();
            var promoted = await repository.GetByIdAsync(pendingId);
            var tokenBeforeExpire = promoted!.RowVersion.ToArray();
            await repository.PromoteToReadyForPickupAsync(
                pendingId,
                copyId,
                DateTime.UtcNow.AddHours(-60));

            var sweep = await service.ExpireOverdueAsync(staffId);
            Assert.Equal(1, sweep.ExpiredCount);

            var expired = await repository.GetByIdAsync(pendingId);
            Assert.Equal(ReservationStatus.Expired, expired!.Status);
            Assert.False(tokenBeforeExpire.SequenceEqual(expired.RowVersion));
            Assert.Equal(copyId, expired.AssignedBookCopyId);
            Assert.Null(expired.BookCopyId);
        }
    }
}
