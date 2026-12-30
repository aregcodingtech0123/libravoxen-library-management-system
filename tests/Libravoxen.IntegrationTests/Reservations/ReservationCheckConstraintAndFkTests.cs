using Libravoxen.Application.Reservations;
using Libravoxen.Infrastructure.Database;
using Libravoxen.Infrastructure.Persistence;
using Libravoxen.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Libravoxen.IntegrationTests.Reservations;

public class ReservationCheckConstraintAndFkTests : IClassFixture<LibravoxenWebApplicationFactory>
{
    private readonly LibravoxenWebApplicationFactory _factory;

    public ReservationCheckConstraintAndFkTests(LibravoxenWebApplicationFactory factory)
    {
        _factory = factory;
        DatabaseConnectionGuard.EnsureIntegrationTestSqlServerCatalog(_factory.ConnectionString);
        Assert.DoesNotContain("LibravoxenDb", _factory.DatabaseName, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("LibravoxenQaDb", _factory.DatabaseName, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task CheckConstraint_RejectsPendingWithBookCopyId()
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<LibravoxenDbContext>();
        var seed = await ReservationTestSeed.SeedAsync(db, bookCount: 1);

        await Assert.ThrowsAnyAsync<Exception>(() => db.Database.ExecuteSqlInterpolatedAsync(
            $"""
            INSERT INTO Reservations
            (Id, MemberId, BookId, BookCopyId, Status, QueueTicket, ReservedAtUtc, CreatedAtUtc, CreatedByUserId)
            VALUES ({Guid.NewGuid()}, {seed.Member.Id}, {seed.Books[0].Id}, {seed.Copies[0].Id},
                    'Pending', 1, {DateTime.UtcNow}, {DateTime.UtcNow}, {seed.CreatedByUserId})
            """));
    }

    [Fact]
    public async Task Restrict_PreventsDeletingBookWithReservation()
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<LibravoxenDbContext>();
        var repository = scope.ServiceProvider.GetRequiredService<IReservationRepository>();
        var seed = await ReservationTestSeed.SeedAsync(db, bookCount: 1);
        await repository.CreatePendingReservationAsync(seed.Member.Id, seed.Books[0].Id, seed.CreatedByUserId);

        await Assert.ThrowsAnyAsync<Exception>(() =>
            db.Database.ExecuteSqlInterpolatedAsync($"DELETE FROM Books WHERE Id = {seed.Books[0].Id}"));
    }

    [Fact]
    public async Task Restrict_PreventsDeletingCopyReferencedByAssignedBookCopyId()
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<LibravoxenDbContext>();
        var repository = scope.ServiceProvider.GetRequiredService<IReservationRepository>();
        var seed = await ReservationTestSeed.SeedAsync(db, bookCount: 1);
        var created = await repository.CreatePendingReservationAsync(
            seed.Member.Id,
            seed.Books[0].Id,
            seed.CreatedByUserId);
        await repository.PromoteToReadyForPickupAsync(created.Id, seed.Copies[0].Id, DateTime.UtcNow);
        await repository.CancelAsync(
            created.Id,
            ReservationTransitionValidator.StaffActor,
            seed.CreatedByUserId,
            "test",
            DateTime.UtcNow);

        await Assert.ThrowsAnyAsync<Exception>(() =>
            db.Database.ExecuteSqlInterpolatedAsync($"DELETE FROM BookCopies WHERE Id = {seed.Copies[0].Id}"));
    }

    [Fact]
    public async Task Migrate_SecondInvocationIsNoOp()
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<LibravoxenDbContext>();
        await db.Database.MigrateAsync();
        await db.Database.MigrateAsync();
        Assert.Contains(
            await db.Database.GetAppliedMigrationsAsync(),
            m => m.Contains("AddReservationsSqlServer", StringComparison.Ordinal));
    }
}
