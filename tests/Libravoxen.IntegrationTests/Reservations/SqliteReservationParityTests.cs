using Libravoxen.Application.Common.Exceptions;
using Libravoxen.Application.Reservations;
using Libravoxen.Domain.Reservations;
using Libravoxen.Infrastructure.Persistence;
using Libravoxen.IntegrationTests.Infrastructure;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Libravoxen.IntegrationTests.Reservations;

public class SqliteReservationParityTests : IClassFixture<SqliteReservationWebApplicationFactory>
{
    private readonly SqliteReservationWebApplicationFactory _factory;

    public SqliteReservationParityTests(SqliteReservationWebApplicationFactory factory)
    {
        _factory = factory;
        _factory.CreateClient();
    }

    [Fact]
    public async Task SqliteRuntime_SupportsReturning()
    {
        await using var connection = new SqliteConnection(_factory.ConnectionString);
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT sqlite_version()";
        var versionText = (string)(await command.ExecuteScalarAsync() ?? "0");
        var version = Version.Parse(versionText.Split('-')[0]);
        Assert.True(version >= new Version(3, 35), $"SQLite {versionText} must be >= 3.35");
    }

    [Fact]
    public async Task CreatePending_EnforcesMaxThree()
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<LibravoxenDbContext>();
        var repository = scope.ServiceProvider.GetRequiredService<IReservationRepository>();
        var seed = await ReservationTestSeed.SeedAsync(db, bookCount: 4);

        for (var i = 0; i < 3; i++)
        {
            await repository.CreatePendingReservationAsync(seed.Member.Id, seed.Books[i].Id, seed.CreatedByUserId);
        }

        await Assert.ThrowsAsync<ConflictException>(() =>
            repository.CreatePendingReservationAsync(seed.Member.Id, seed.Books[3].Id, seed.CreatedByUserId));
    }

    [Fact]
    public async Task R6_1_SqliteConcurrentCreates_OneSuccessOneConflict()
    {
        Guid memberId;
        Guid createdBy;
        Guid bookC;
        Guid bookD;

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<LibravoxenDbContext>();
            var repository = scope.ServiceProvider.GetRequiredService<IReservationRepository>();
            var seed = await ReservationTestSeed.SeedAsync(db, bookCount: 4);
            memberId = seed.Member.Id;
            createdBy = seed.CreatedByUserId;
            await repository.CreatePendingReservationAsync(memberId, seed.Books[0].Id, createdBy);
            await repository.CreatePendingReservationAsync(memberId, seed.Books[1].Id, createdBy);
            bookC = seed.Books[2].Id;
            bookD = seed.Books[3].Id;
        }

        _factory.Gate.EnableForTest();
        try
        {
            async Task<bool> TryCreate(Guid bookId)
            {
                using var scope = _factory.Services.CreateScope();
                var repository = scope.ServiceProvider.GetRequiredService<IReservationRepository>();
                try
                {
                    await repository.CreatePendingReservationAsync(memberId, bookId, createdBy);
                    return true;
                }
                catch (ConflictException)
                {
                    return false;
                }
            }

            var results = await Task.WhenAll(TryCreate(bookC), TryCreate(bookD));
            Assert.Equal(1, results.Count(success => success));
            Assert.Equal(1, results.Count(success => !success));
        }
        finally
        {
            _factory.Gate.Disable();
        }
    }

    [Fact]
    public async Task CheckConstraint_RejectsPendingWithCopy()
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<LibravoxenDbContext>();
        var seed = await ReservationTestSeed.SeedAsync(db, bookCount: 1);

        await Assert.ThrowsAnyAsync<Exception>(() => db.Database.ExecuteSqlInterpolatedAsync(
            $"""
            INSERT INTO Reservations
            (Id, MemberId, BookId, BookCopyId, Status, QueueTicket, ReservedAtUtc, CreatedAtUtc, CreatedByUserId, RowVersion)
            VALUES ({Guid.NewGuid()}, {seed.Member.Id}, {seed.Books[0].Id}, {seed.Copies[0].Id},
                    'Pending', 1, {DateTime.UtcNow:o}, {DateTime.UtcNow:o}, {seed.CreatedByUserId}, x'01')
            """));
    }

    [Fact]
    public async Task AssignedHistory_SurvivesCancel()
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<LibravoxenDbContext>();
        var repository = scope.ServiceProvider.GetRequiredService<IReservationRepository>();
        var seed = await ReservationTestSeed.SeedAsync(db, bookCount: 1);
        var created = await repository.CreatePendingReservationAsync(seed.Member.Id, seed.Books[0].Id, seed.CreatedByUserId);
        await repository.PromoteToReadyForPickupAsync(created.Id, seed.Copies[0].Id, DateTime.UtcNow);
        await repository.CancelAsync(
            created.Id,
            ReservationTransitionValidator.StaffActor,
            seed.CreatedByUserId,
            "x",
            DateTime.UtcNow);
        var reloaded = await repository.GetByIdAsync(created.Id);
        Assert.NotNull(reloaded);
        Assert.Equal(ReservationStatus.Cancelled, reloaded.Status);
        Assert.Null(reloaded.BookCopyId);
        Assert.Equal(seed.Copies[0].Id, reloaded.AssignedBookCopyId);
    }
}
