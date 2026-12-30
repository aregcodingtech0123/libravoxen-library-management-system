using Libravoxen.Application.Common.Exceptions;
using Libravoxen.Application.Common.Transactions;
using Libravoxen.Application.Reservations;
using Libravoxen.Application.Reservations.Dtos;
using Libravoxen.Domain.Entities;
using Libravoxen.Domain.Reservations;
using Libravoxen.Infrastructure.Persistence;
using Libravoxen.IntegrationTests.Infrastructure;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Libravoxen.IntegrationTests.Reservations;

public class ReservationTransactionAndAllocationTests : IClassFixture<LibravoxenWebApplicationFactory>
{
    private readonly LibravoxenWebApplicationFactory _factory;

    public ReservationTransactionAndAllocationTests(LibravoxenWebApplicationFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task ParticipateModeMethods_WithoutActiveTransaction_ThrowInvalidOperationException()
    {
        using var scope = _factory.Services.CreateScope();
        var repository = scope.ServiceProvider.GetRequiredService<IReservationRepository>();
        var allocation = scope.ServiceProvider.GetRequiredService<IReservationAllocationService>();

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            repository.CreatePendingInCurrentTransactionAsync(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid()));
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            repository.CancelInCurrentTransactionAsync(Guid.NewGuid(), "Staff", Guid.NewGuid(), "reason", DateTime.UtcNow));
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            repository.ExpireOverdueInCurrentTransactionAsync(Guid.NewGuid(), DateTime.UtcNow));
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            repository.CancelAllActiveInCurrentTransactionAsync(Guid.NewGuid(), DateTime.UtcNow));
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            repository.RemoveCounterIfExistsAsync(Guid.NewGuid()));
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            allocation.TryPromoteAvailableCopiesAsync(Guid.NewGuid(), DateTime.UtcNow));
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            repository.PromoteInCurrentTransactionAsync(
                new Reservation
                {
                    Id = Guid.NewGuid(),
                    Status = ReservationStatus.Pending,
                    BookId = Guid.NewGuid(),
                    MemberId = Guid.NewGuid(),
                    QueueTicket = 1,
                    ReservedAtUtc = DateTime.UtcNow,
                    CreatedAtUtc = DateTime.UtcNow,
                    CreatedByUserId = Guid.NewGuid()
                },
                Guid.NewGuid(),
                DateTime.UtcNow));
    }

    [Fact]
    public async Task CreatePendingReservationAsync_InsideActiveHostTransaction_ThrowsInvalidOperationException()
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<LibravoxenDbContext>();
        var coordinator = scope.ServiceProvider.GetRequiredService<ILibravoxenTransactionCoordinator>();
        var repository = scope.ServiceProvider.GetRequiredService<IReservationRepository>();
        var seed = await ReservationTestSeed.SeedAsync(db, bookCount: 1);
        var bookId = seed.Books[0].Id;

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            coordinator.ExecuteInTransactionAsync(
                ct => repository.CreatePendingReservationAsync(
                    seed.Member.Id,
                    bookId,
                    seed.CreatedByUserId,
                    ct),
                useWriteLockIsolation: true));
    }

    [Fact]
    public async Task SharedHostTransaction_CreateAndPromote_CommitsAtomically()
    {
        Guid reservationId;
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

            var created = await coordinator.ExecuteWithTransientRetryAsync(
                async ct =>
                {
                    var pending = await repository.CreatePendingInCurrentTransactionAsync(
                        seed.Member.Id,
                        bookId,
                        seed.CreatedByUserId,
                        ct);
                    var promoted = await allocation.TryPromoteAvailableCopiesAsync(bookId, now, cancellationToken: ct);
                    Assert.Equal(1, promoted);
                    return pending;
                },
                useWriteLockIsolation: true);

            reservationId = created.Id;
        }

        using (var verifyScope = _factory.Services.CreateScope())
        {
            var repository = verifyScope.ServiceProvider.GetRequiredService<IReservationRepository>();
            var persisted = await repository.GetByIdAsync(reservationId);
            Assert.NotNull(persisted);
            Assert.Equal(ReservationStatus.ReadyForPickup, persisted.Status);
            Assert.Equal(copyId, persisted.BookCopyId);
            Assert.Equal(copyId, persisted.AssignedBookCopyId);
            Assert.NotNull(persisted.PickupDeadlineUtc);
        }
    }

    [Fact]
    public async Task SharedHostTransaction_RollbackAfterInsert_RevertsReservationAndCounterAndClearsTracker()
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
                coordinator.ExecuteInTransactionAsync(async ct =>
                {
                    await repository.CreatePendingInCurrentTransactionAsync(
                        seed.Member.Id,
                        bookId,
                        seed.CreatedByUserId,
                        ct);
                    throw new InvalidOperationException("Simulated failure after Pending insert.");
                }));

            Assert.Empty(db.ChangeTracker.Entries<Reservation>());
        }

        using (var verifyScope = _factory.Services.CreateScope())
        {
            var db = verifyScope.ServiceProvider.GetRequiredService<LibravoxenDbContext>();
            Assert.Equal(0, await db.Reservations.CountAsync(r => r.BookId == bookId));
            Assert.False(await db.BookReservationCounters.AnyAsync(c => c.BookId == bookId));
        }
    }

    [Fact]
    public async Task ExecuteWithTransientRetryAsync_ExhaustedDeadlock_ThrowsTransientPersistenceException()
    {
        using var scope = _factory.Services.CreateScope();
        var coordinator = scope.ServiceProvider.GetRequiredService<ILibravoxenTransactionCoordinator>();
        var attempts = 0;

        await Assert.ThrowsAsync<TransientPersistenceException>(() =>
            coordinator.ExecuteWithTransientRetryAsync(
                _ =>
                {
                    attempts++;
                    throw CreateSqlDeadlockException();
                }));

        Assert.Equal(EfCoreTransactionCoordinator.MaxTransientRetries, attempts);
    }

    [Fact]
    public async Task GetLendableCopyIdsForBookAsync_ExcludesActiveLoansAndReadyHolds()
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<LibravoxenDbContext>();
        var repository = scope.ServiceProvider.GetRequiredService<IReservationRepository>();
        var seed = await ReservationTestSeed.SeedAsync(db, bookCount: 1);
        var bookId = seed.Books[0].Id;

        var copyLoaned = seed.Copies[0];
        var copyReady = new BookCopy { Id = Guid.NewGuid(), BookId = bookId, Barcode = $"LEND-R-{Guid.NewGuid():N}"[..16] };
        var copyFree = new BookCopy { Id = Guid.NewGuid(), BookId = bookId, Barcode = $"LEND-F-{Guid.NewGuid():N}"[..16] };
        db.BookCopies.AddRange(copyReady, copyFree);
        db.Loans.Add(new Loan
        {
            Id = Guid.NewGuid(),
            MemberId = seed.Member.Id,
            BookCopyId = copyLoaned.Id,
            CheckedOutAtUtc = DateTime.UtcNow.AddDays(-1),
            DueAtUtc = DateTime.UtcNow.AddDays(13)
        });
        await db.SaveChangesAsync();

        var r1 = await repository.CreatePendingReservationAsync(seed.Member.Id, bookId, seed.CreatedByUserId);
        await repository.PromoteToReadyForPickupAsync(r1.Id, copyReady.Id, DateTime.UtcNow);

        var lendable = await repository.GetLendableCopyIdsForBookAsync(bookId);
        Assert.Single(lendable);
        Assert.Equal(copyFree.Id, lendable[0]);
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
            Assert.True(inactivePending.QueueTicket < activePending.QueueTicket);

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
            Assert.Null(inactiveAfter.BookCopyId);
            Assert.Equal(ReservationStatus.ReadyForPickup, activeAfter.Status);
            Assert.Equal(copyId, activeAfter.BookCopyId);
        }
    }

    [Fact]
    public async Task ListAsync_AndCountLowerPendingTickets_ReturnFilteredResultsAndRank()
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<LibravoxenDbContext>();
        var repository = scope.ServiceProvider.GetRequiredService<IReservationRepository>();
        var seed1 = await ReservationTestSeed.SeedAsync(db, bookCount: 1);
        var seed2 = await ReservationTestSeed.SeedAsync(db, bookCount: 1);
        var bookId = seed1.Books[0].Id;

        var r1 = await repository.CreatePendingReservationAsync(seed1.Member.Id, bookId, seed1.CreatedByUserId);
        var r2 = await repository.CreatePendingReservationAsync(seed2.Member.Id, bookId, seed2.CreatedByUserId);

        var list = await repository.ListAsync(new ReservationListFilter(BookId: bookId, Status: ReservationStatus.Pending), 0, 10);
        Assert.Equal(2, list.TotalCount);
        Assert.Equal(0, await repository.CountLowerPendingTicketsAsync(bookId, r1.QueueTicket));
        Assert.Equal(1, await repository.CountLowerPendingTicketsAsync(bookId, r2.QueueTicket));
    }

    private static SqlException CreateSqlDeadlockException()
    {
        var errorCtor = typeof(SqlError).GetConstructors(
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)
            .OrderByDescending(c => c.GetParameters().Length)
            .First();
        var parameters = errorCtor.GetParameters();
        var args = new object?[parameters.Length];
        args[0] = 1205;
        args[1] = (byte)0;
        args[2] = (byte)13;
        args[3] = "test-server";
        args[4] = "Transaction was deadlocked.";
        args[5] = "proc";
        args[6] = 1;
        var sqlError = (SqlError)errorCtor.Invoke(args);

        var colCtor = typeof(SqlErrorCollection).GetConstructor(
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance,
            null,
            Type.EmptyTypes,
            null)!;
        var collection = (SqlErrorCollection)colCtor.Invoke(null);
        typeof(SqlErrorCollection)
            .GetMethod("Add", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!
            .Invoke(collection, [sqlError]);

        var createMethod = typeof(SqlException).GetMethod(
            "CreateException",
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static,
            null,
            [typeof(SqlErrorCollection), typeof(string)],
            null)!;
        return (SqlException)createMethod.Invoke(null, [collection, "16.0.0"])!;
    }
}
