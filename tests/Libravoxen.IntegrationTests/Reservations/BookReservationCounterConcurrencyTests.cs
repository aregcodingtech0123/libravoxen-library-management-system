using Libravoxen.Application.Common.Exceptions;
using Libravoxen.Application.Reservations;
using Libravoxen.Infrastructure.Persistence;
using Libravoxen.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Libravoxen.IntegrationTests.Reservations;

public class BookReservationCounterConcurrencyTests : IClassFixture<ConcurrentReservationWebApplicationFactory>
{
    private readonly ConcurrentReservationWebApplicationFactory _factory;

    public BookReservationCounterConcurrencyTests(ConcurrentReservationWebApplicationFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task T1_TwoFirstTimeCreatesSameBook_AssignDistinctTickets()
    {
        Guid memberA;
        Guid memberB;
        Guid bookId;
        Guid createdBy;

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<LibravoxenDbContext>();
            var seedA = await ReservationTestSeed.SeedAsync(db, bookCount: 1);
            var seedB = await ReservationTestSeed.SeedAsync(db, bookCount: 0);
            memberA = seedA.Member.Id;
            memberB = seedB.Member.Id;
            bookId = seedA.Books[0].Id;
            createdBy = seedA.CreatedByUserId;
        }

        _factory.Gate.EnableForTest();
        try
        {
            var results = await Task.WhenAll(
                CreateOnNewScope(memberA, bookId, createdBy),
                CreateOnNewScope(memberB, bookId, createdBy));
            var tickets = results.Select(r => r.QueueTicket).OrderBy(t => t).ToArray();
            Assert.Equal(new long[] { 1, 2 }, tickets);
        }
        finally
        {
            _factory.Gate.Disable();
        }
    }

    [Fact]
    public async Task T1b_DuplicateActiveSameMemberAndBook_IsPermanentConflictNotInitRetry()
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<LibravoxenDbContext>();
        var repository = scope.ServiceProvider.GetRequiredService<IReservationRepository>();
        var seed = await ReservationTestSeed.SeedAsync(db, bookCount: 1);

        await repository.CreatePendingReservationAsync(seed.Member.Id, seed.Books[0].Id, seed.CreatedByUserId);
        await Assert.ThrowsAsync<ConflictException>(() =>
            repository.CreatePendingReservationAsync(seed.Member.Id, seed.Books[0].Id, seed.CreatedByUserId));
    }

    [Fact]
    public async Task T2_ConcurrentAllocAfterInit_AssignsDistinctSequentialTickets()
    {
        Guid memberB;
        Guid memberC;
        Guid bookId;
        Guid createdBy;

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<LibravoxenDbContext>();
            var repository = scope.ServiceProvider.GetRequiredService<IReservationRepository>();
            var seedA = await ReservationTestSeed.SeedAsync(db, bookCount: 1);
            var seedB = await ReservationTestSeed.SeedAsync(db, bookCount: 0);
            var seedC = await ReservationTestSeed.SeedAsync(db, bookCount: 0);
            bookId = seedA.Books[0].Id;
            createdBy = seedA.CreatedByUserId;
            memberB = seedB.Member.Id;
            memberC = seedC.Member.Id;
            await repository.CreatePendingReservationAsync(seedA.Member.Id, bookId, createdBy);
        }

        _factory.Gate.EnableForTest();
        try
        {
            var results = await Task.WhenAll(
                CreateOnNewScope(memberB, bookId, createdBy),
                CreateOnNewScope(memberC, bookId, createdBy));
            var tickets = results.Select(r => r.QueueTicket).OrderBy(t => t).ToArray();
            Assert.Equal(new long[] { 2, 3 }, tickets);
        }
        finally
        {
            _factory.Gate.Disable();
        }

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<LibravoxenDbContext>();
            var counter = await db.BookReservationCounters.SingleAsync(c => c.BookId == bookId);
            Assert.Equal(4L, counter.NextTicket);
        }
    }

    [Fact]
    public async Task T3_CounterPkInitRace_ProducesSingleCounterAndDistinctTickets()
    {
        Guid memberA;
        Guid memberB;
        Guid bookId;
        Guid createdBy;

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<LibravoxenDbContext>();
            var seedA = await ReservationTestSeed.SeedAsync(db, bookCount: 1);
            var seedB = await ReservationTestSeed.SeedAsync(db, bookCount: 0);
            memberA = seedA.Member.Id;
            memberB = seedB.Member.Id;
            bookId = seedA.Books[0].Id;
            createdBy = seedA.CreatedByUserId;
            Assert.False(await db.BookReservationCounters.AnyAsync(c => c.BookId == bookId));
        }

        _factory.Gate.EnableForTest();
        try
        {
            var results = await Task.WhenAll(
                CreateOnNewScope(memberA, bookId, createdBy),
                CreateOnNewScope(memberB, bookId, createdBy));
            var tickets = results.Select(r => r.QueueTicket).Distinct().OrderBy(t => t).ToArray();
            Assert.Equal(new long[] { 1, 2 }, tickets);
        }
        finally
        {
            _factory.Gate.Disable();
        }

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<LibravoxenDbContext>();
            Assert.Equal(1, await db.BookReservationCounters.CountAsync(c => c.BookId == bookId));
            var counter = await db.BookReservationCounters.SingleAsync(c => c.BookId == bookId);
            Assert.Equal(3L, counter.NextTicket);
            Assert.Equal(2, await db.Reservations.CountAsync(r => r.BookId == bookId));
        }
    }

    [Fact]
    public async Task T7_ParallelCreatesOnDifferentBooks_EachBookStartsAtTicketOne()
    {
        Guid memberA;
        Guid memberB;
        Guid bookA;
        Guid bookB;
        Guid createdBy;

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<LibravoxenDbContext>();
            var seed = await ReservationTestSeed.SeedAsync(db, bookCount: 2);
            var extraMember = await ReservationTestSeed.SeedAsync(db, bookCount: 0);
            memberA = seed.Member.Id;
            memberB = extraMember.Member.Id;
            bookA = seed.Books[0].Id;
            bookB = seed.Books[1].Id;
            createdBy = seed.CreatedByUserId;
        }

        _factory.Gate.EnableForTest();
        try
        {
            var results = await Task.WhenAll(
                CreateOnNewScope(memberA, bookA, createdBy),
                CreateOnNewScope(memberB, bookB, createdBy));
            Assert.Equal(1, results[0].QueueTicket);
            Assert.Equal(1, results[1].QueueTicket);
            Assert.NotEqual(results[0].BookId, results[1].BookId);
        }
        finally
        {
            _factory.Gate.Disable();
        }

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<LibravoxenDbContext>();
            var counterA = await db.BookReservationCounters.SingleAsync(c => c.BookId == bookA);
            var counterB = await db.BookReservationCounters.SingleAsync(c => c.BookId == bookB);
            Assert.Equal(2L, counterA.NextTicket);
            Assert.Equal(2L, counterB.NextTicket);
        }
    }

    [Fact]
    public async Task FailedCreate_RollsBackCounterAndDoesNotConsumeTicket()
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<LibravoxenDbContext>();
        var repository = scope.ServiceProvider.GetRequiredService<IReservationRepository>();
        var seed = await ReservationTestSeed.SeedAsync(db, bookCount: 1);
        var missingUserId = Guid.NewGuid();

        await Assert.ThrowsAnyAsync<Exception>(() =>
            repository.CreatePendingReservationAsync(seed.Member.Id, seed.Books[0].Id, missingUserId));

        Assert.False(await db.BookReservationCounters.AnyAsync(c => c.BookId == seed.Books[0].Id));
        Assert.Equal(0, await db.Reservations.CountAsync(r => r.BookId == seed.Books[0].Id));

        var created = await repository.CreatePendingReservationAsync(
            seed.Member.Id,
            seed.Books[0].Id,
            seed.CreatedByUserId);
        Assert.Equal(1, created.QueueTicket);
    }

    private async Task<Libravoxen.Domain.Entities.Reservation> CreateOnNewScope(
        Guid memberId,
        Guid bookId,
        Guid createdByUserId)
    {
        using var scope = _factory.Services.CreateScope();
        var repository = scope.ServiceProvider.GetRequiredService<IReservationRepository>();
        return await repository.CreatePendingReservationAsync(memberId, bookId, createdByUserId);
    }
}
