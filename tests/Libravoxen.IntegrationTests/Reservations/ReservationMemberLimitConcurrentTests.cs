using Libravoxen.Application.Common.Exceptions;
using Libravoxen.Application.Reservations;
using Libravoxen.Infrastructure.Persistence;
using Libravoxen.IntegrationTests.Infrastructure;
using Microsoft.Extensions.DependencyInjection;

namespace Libravoxen.IntegrationTests.Reservations;

public class ReservationMemberLimitConcurrentTests : IClassFixture<ConcurrentReservationWebApplicationFactory>
{
    private readonly ConcurrentReservationWebApplicationFactory _factory;

    public ReservationMemberLimitConcurrentTests(ConcurrentReservationWebApplicationFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task R6_1_TwoConcurrentCreatesAtTwoActive_OneSuccessOneConflict()
    {
        Guid memberId;
        Guid createdBy;
        Guid bookA;
        Guid bookB;
        Guid bookC;
        Guid bookD;

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<LibravoxenDbContext>();
            var repository = scope.ServiceProvider.GetRequiredService<IReservationRepository>();
            var seed = await ReservationTestSeed.SeedAsync(db, bookCount: 4);
            memberId = seed.Member.Id;
            createdBy = seed.CreatedByUserId;
            bookA = seed.Books[0].Id;
            bookB = seed.Books[1].Id;
            bookC = seed.Books[2].Id;
            bookD = seed.Books[3].Id;
            await repository.CreatePendingReservationAsync(memberId, bookA, createdBy);
            await repository.CreatePendingReservationAsync(memberId, bookB, createdBy);
        }

        _factory.Gate.EnableForTest();
        try
        {
            var task1 = CreateOnNewScope(memberId, bookC, createdBy);
            var task2 = CreateOnNewScope(memberId, bookD, createdBy);
            var results = await Task.WhenAll(Wrap(task1), Wrap(task2));

            Assert.Equal(1, results.Count(r => r.Succeeded));
            Assert.Equal(1, results.Count(r => r.Conflict));
            Assert.DoesNotContain(results, r => r.Unexpected);
        }
        finally
        {
            _factory.Gate.Disable();
        }

        using (var scope = _factory.Services.CreateScope())
        {
            var repository = scope.ServiceProvider.GetRequiredService<IReservationRepository>();
            Assert.Equal(3, await repository.CountActiveReservationsForMemberAsync(memberId));
        }
    }

    [Fact]
    public async Task R6_3_DifferentMembersCanCreateConcurrently()
    {
        Guid memberA;
        Guid memberB;
        Guid createdBy;
        Guid bookA;
        Guid bookB;

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<LibravoxenDbContext>();
            var seedA = await ReservationTestSeed.SeedAsync(db, bookCount: 1);
            var seedB = await ReservationTestSeed.SeedAsync(db, bookCount: 1);
            memberA = seedA.Member.Id;
            memberB = seedB.Member.Id;
            createdBy = seedA.CreatedByUserId;
            bookA = seedA.Books[0].Id;
            bookB = seedB.Books[0].Id;
        }

        _factory.Gate.EnableForTest();
        try
        {
            var results = await Task.WhenAll(
                Wrap(CreateOnNewScope(memberA, bookA, createdBy)),
                Wrap(CreateOnNewScope(memberB, bookB, createdBy)));
            Assert.Equal(2, results.Count(r => r.Succeeded));
        }
        finally
        {
            _factory.Gate.Disable();
        }
    }

    private async Task CreateOnNewScope(Guid memberId, Guid bookId, Guid createdByUserId)
    {
        using var scope = _factory.Services.CreateScope();
        var repository = scope.ServiceProvider.GetRequiredService<IReservationRepository>();
        await repository.CreatePendingReservationAsync(memberId, bookId, createdByUserId);
    }

    private static async Task<(bool Succeeded, bool Conflict, bool Unexpected)> Wrap(Task task)
    {
        try
        {
            await task;
            return (true, false, false);
        }
        catch (ConflictException)
        {
            return (false, true, false);
        }
        catch
        {
            return (false, false, true);
        }
    }
}
