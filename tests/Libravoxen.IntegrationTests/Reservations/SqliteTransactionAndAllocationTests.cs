using Libravoxen.Application.Common.Exceptions;
using Libravoxen.Application.Common.Transactions;
using Libravoxen.Application.Reservations;
using Libravoxen.Domain.Entities;
using Libravoxen.Domain.Reservations;
using Libravoxen.Infrastructure.Persistence;
using Libravoxen.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Libravoxen.IntegrationTests.Reservations;

public class SqliteTransactionAndAllocationTests : IClassFixture<SqliteReservationWebApplicationFactory>
{
    private readonly SqliteReservationWebApplicationFactory _factory;

    public SqliteTransactionAndAllocationTests(SqliteReservationWebApplicationFactory factory)
    {
        _factory = factory;
        _factory.CreateClient();
    }

    [Fact]
    public async Task SharedHostTransaction_CreateAndPromote_RotatesRowVersionAndCommits()
    {
        Guid reservationId;
        byte[] initialToken;

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<LibravoxenDbContext>();
            var coordinator = scope.ServiceProvider.GetRequiredService<ILibravoxenTransactionCoordinator>();
            var repository = scope.ServiceProvider.GetRequiredService<IReservationRepository>();
            var allocation = scope.ServiceProvider.GetRequiredService<IReservationAllocationService>();
            var seed = await ReservationTestSeed.SeedAsync(db, bookCount: 1);
            var now = DateTime.UtcNow;

            var result = await coordinator.ExecuteWithTransientRetryAsync(
                async ct =>
                {
                    var created = await repository.CreatePendingInCurrentTransactionAsync(
                        seed.Member.Id,
                        seed.Books[0].Id,
                        seed.CreatedByUserId,
                        ct);
                    var token = created.RowVersion.ToArray();
                    await allocation.TryPromoteAvailableCopiesAsync(seed.Books[0].Id, now, cancellationToken: ct);
                    return (created.Id, token);
                },
                useWriteLockIsolation: true);

            reservationId = result.Id;
            initialToken = result.token;
        }

        using (var verifyScope = _factory.Services.CreateScope())
        {
            var repository = verifyScope.ServiceProvider.GetRequiredService<IReservationRepository>();
            var persisted = await repository.GetByIdAsync(reservationId);
            Assert.NotNull(persisted);
            Assert.Equal(ReservationStatus.ReadyForPickup, persisted.Status);
            Assert.False(initialToken.SequenceEqual(persisted.RowVersion));
        }
    }

    [Fact]
    public async Task SharedHostTransaction_RollbackRevertsAllChangesAndClearsTracker()
    {
        Guid bookId;

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<LibravoxenDbContext>();
            var coordinator = scope.ServiceProvider.GetRequiredService<ILibravoxenTransactionCoordinator>();
            var repository = scope.ServiceProvider.GetRequiredService<IReservationRepository>();
            var seed = await ReservationTestSeed.SeedAsync(db, bookCount: 1);
            bookId = seed.Books[0].Id;

            await Assert.ThrowsAsync<InvalidOperationException>(() =>
                coordinator.ExecuteInTransactionAsync(
                    async ct =>
                    {
                        await repository.CreatePendingInCurrentTransactionAsync(
                            seed.Member.Id,
                            bookId,
                            seed.CreatedByUserId,
                            ct);
                        throw new InvalidOperationException("Simulated rollback on SQLite.");
                    },
                    useWriteLockIsolation: true));

            Assert.Empty(db.ChangeTracker.Entries<Libravoxen.Domain.Entities.Reservation>());
        }

        using (var verifyScope = _factory.Services.CreateScope())
        {
            var db = verifyScope.ServiceProvider.GetRequiredService<LibravoxenDbContext>();
            Assert.Equal(0, await db.Reservations.CountAsync(r => r.BookId == bookId));
            Assert.False(await db.BookReservationCounters.AnyAsync(c => c.BookId == bookId));
        }
    }

    [Fact]
    public async Task TryPromoteAvailableCopiesAsync_SkipsInactiveMember_PromotesNextEligibleFifo()
    {
        Guid inactivePendingId;
        Guid activePendingId;
        Guid bookId;
        Guid copyId;

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<LibravoxenDbContext>();
            var coordinator = scope.ServiceProvider.GetRequiredService<ILibravoxenTransactionCoordinator>();
            var repository = scope.ServiceProvider.GetRequiredService<IReservationRepository>();
            var allocation = scope.ServiceProvider.GetRequiredService<IReservationAllocationService>();
            var seed = await ReservationTestSeed.SeedAsync(db, bookCount: 1);
            bookId = seed.Books[0].Id;
            copyId = seed.Copies[0].Id;
            var now = DateTime.UtcNow;

            var inactiveMember = new Member
            {
                Id = Guid.NewGuid(),
                MemberNumber = $"INA-{Guid.NewGuid():N}"[..12],
                FirstName = "Inactive",
                LastName = "Member",
                Email = $"inactive-{Guid.NewGuid():N}@example.com",
                IsActive = false
            };
            db.Members.Add(inactiveMember);
            await db.SaveChangesAsync();

            var inactivePending = await repository.CreatePendingReservationAsync(
                inactiveMember.Id,
                bookId,
                seed.CreatedByUserId);
            var activePending = await repository.CreatePendingReservationAsync(
                seed.Member.Id,
                bookId,
                seed.CreatedByUserId);
            inactivePendingId = inactivePending.Id;
            activePendingId = activePending.Id;

            await coordinator.ExecuteInTransactionAsync(
                async ct =>
                {
                    var promoted = await allocation.TryPromoteAvailableCopiesAsync(bookId, now, cancellationToken: ct);
                    Assert.Equal(1, promoted);
                },
                useWriteLockIsolation: true);
        }

        using (var verifyScope = _factory.Services.CreateScope())
        {
            var repository = verifyScope.ServiceProvider.GetRequiredService<IReservationRepository>();
            var inactiveAfter = await repository.GetByIdAsync(inactivePendingId);
            var activeAfter = await repository.GetByIdAsync(activePendingId);

            Assert.NotNull(inactiveAfter);
            Assert.NotNull(activeAfter);
            Assert.Equal(ReservationStatus.Pending, inactiveAfter.Status);
            Assert.Equal(ReservationStatus.ReadyForPickup, activeAfter.Status);
            Assert.Equal(copyId, activeAfter.BookCopyId);
        }
    }

    [Fact]
    public async Task MultiRowExpireAndCancel_RotateRowVersionTokensOnSqlite()
    {
        Guid r1Id;
        Guid r2Id;
        byte[] r1TokenBefore;
        byte[] r2TokenBefore;

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<LibravoxenDbContext>();
            var coordinator = scope.ServiceProvider.GetRequiredService<ILibravoxenTransactionCoordinator>();
            var repository = scope.ServiceProvider.GetRequiredService<IReservationRepository>();
            var seed = await ReservationTestSeed.SeedAsync(db, bookCount: 2);

            var r1 = await repository.CreatePendingReservationAsync(seed.Member.Id, seed.Books[0].Id, seed.CreatedByUserId);
            var r2 = await repository.CreatePendingReservationAsync(seed.Member.Id, seed.Books[1].Id, seed.CreatedByUserId);
            await repository.PromoteToReadyForPickupAsync(r1.Id, seed.Copies[0].Id, DateTime.UtcNow.AddHours(-60));

            r1Id = r1.Id;
            r2Id = r2.Id;
            r1TokenBefore = (await repository.GetByIdAsync(r1Id))!.RowVersion.ToArray();
            r2TokenBefore = (await repository.GetByIdAsync(r2Id))!.RowVersion.ToArray();

            await coordinator.ExecuteInTransactionAsync(async ct =>
            {
                await repository.ExpireOverdueInCurrentTransactionAsync(seed.CreatedByUserId, DateTime.UtcNow, ct);
                await repository.CancelInCurrentTransactionAsync(
                    r2Id,
                    ReservationTransitionValidator.StaffActor,
                    seed.CreatedByUserId,
                    "batch",
                    DateTime.UtcNow,
                    ct);
            }, useWriteLockIsolation: true);
        }

        using (var verifyScope = _factory.Services.CreateScope())
        {
            var repository = verifyScope.ServiceProvider.GetRequiredService<IReservationRepository>();
            var r1After = await repository.GetByIdAsync(r1Id);
            var r2After = await repository.GetByIdAsync(r2Id);

            Assert.NotNull(r1After);
            Assert.NotNull(r2After);
            Assert.Equal(ReservationStatus.Expired, r1After.Status);
            Assert.Equal(ReservationStatus.Cancelled, r2After.Status);
            Assert.False(r1TokenBefore.SequenceEqual(r1After.RowVersion));
            Assert.False(r2TokenBefore.SequenceEqual(r2After.RowVersion));
        }
    }
}
