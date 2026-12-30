using Libravoxen.Infrastructure.Database;
using Libravoxen.Infrastructure.Persistence;
using Libravoxen.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Libravoxen.IntegrationTests.Reservations;

public sealed class ReservationMandatoryCheckConstraintSqlServerTests : IClassFixture<LibravoxenWebApplicationFactory>
{
    private readonly LibravoxenWebApplicationFactory _factory;

    public ReservationMandatoryCheckConstraintSqlServerTests(LibravoxenWebApplicationFactory factory)
    {
        _factory = factory;
        DatabaseConnectionGuard.EnsureIntegrationTestSqlServerCatalog(_factory.ConnectionString);
        Assert.DoesNotContain("LibravoxenDb", _factory.DatabaseName, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("LibravoxenQaDb", _factory.DatabaseName, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public Task StatusDomain_RejectsInvalidStatus()
        => ReservationCheckConstraintCases.StatusDomain_RejectsInvalidStatusAsync(_factory.Services, sqlite: false);

    [Fact]
    public Task Pending_RejectsFulfilledLoanId()
        => ReservationCheckConstraintCases.Pending_RejectsFulfilledLoanIdAsync(_factory.Services, sqlite: false);

    [Fact]
    public Task Pending_RejectsTerminalCompletedTimestamp()
        => ReservationCheckConstraintCases.Pending_RejectsTerminalCompletedTimestampAsync(_factory.Services, sqlite: false);

    [Fact]
    public Task ReadyForPickup_RejectsMissingBookCopyId()
        => ReservationCheckConstraintCases.ReadyForPickup_RejectsMissingBookCopyIdAsync(_factory.Services, sqlite: false);

    [Fact]
    public Task ReadyForPickup_RejectsFulfilledLoanId()
        => ReservationCheckConstraintCases.ReadyForPickup_RejectsFulfilledLoanIdAsync(_factory.Services, sqlite: false);

    [Fact]
    public Task Completed_RejectsMissingFulfilledLoanId()
        => ReservationCheckConstraintCases.Completed_RejectsMissingFulfilledLoanIdAsync(_factory.Services, sqlite: false);

    [Fact]
    public Task Completed_RejectsMutuallyExclusiveCancelledTimestamp()
        => ReservationCheckConstraintCases.Completed_RejectsMutuallyExclusiveCancelledTimestampAsync(_factory.Services, sqlite: false);

    [Fact]
    public Task Cancelled_RejectsOperationalBookCopyId()
        => ReservationCheckConstraintCases.Cancelled_RejectsOperationalBookCopyIdAsync(_factory.Services, sqlite: false);

    [Fact]
    public Task Expired_RejectsMutuallyExclusiveCompletedTimestamp()
        => ReservationCheckConstraintCases.Expired_RejectsMutuallyExclusiveCompletedTimestampAsync(_factory.Services, sqlite: false);

    [Fact]
    public Task AssignedBookCopyId_RejectsPendingWithHistoricalCopy()
        => ReservationCheckConstraintCases.AssignedBookCopyId_RejectsPendingWithHistoricalCopyAsync(_factory.Services, sqlite: false);

    [Fact]
    public Task StatusColumns_RejectsPendingWithBookCopyId()
        => ReservationCheckConstraintCases.StatusColumns_RejectsPendingWithBookCopyIdAsync(_factory.Services, sqlite: false);
}

public sealed class ReservationMandatoryCheckConstraintSqliteTests : IClassFixture<SqliteReservationWebApplicationFactory>
{
    private readonly SqliteReservationWebApplicationFactory _factory;

    public ReservationMandatoryCheckConstraintSqliteTests(SqliteReservationWebApplicationFactory factory)
    {
        _factory = factory;
        _factory.CreateClient();
        DatabaseConnectionGuard.EnsureIntegrationTestSqliteDataSource(
            _factory.ConnectionString,
            Path.GetTempPath());
    }

    [Fact]
    public Task StatusDomain_RejectsInvalidStatus()
        => ReservationCheckConstraintCases.StatusDomain_RejectsInvalidStatusAsync(_factory.Services, sqlite: true);

    [Fact]
    public Task Pending_RejectsFulfilledLoanId()
        => ReservationCheckConstraintCases.Pending_RejectsFulfilledLoanIdAsync(_factory.Services, sqlite: true);

    [Fact]
    public Task Pending_RejectsTerminalCompletedTimestamp()
        => ReservationCheckConstraintCases.Pending_RejectsTerminalCompletedTimestampAsync(_factory.Services, sqlite: true);

    [Fact]
    public Task ReadyForPickup_RejectsMissingBookCopyId()
        => ReservationCheckConstraintCases.ReadyForPickup_RejectsMissingBookCopyIdAsync(_factory.Services, sqlite: true);

    [Fact]
    public Task ReadyForPickup_RejectsFulfilledLoanId()
        => ReservationCheckConstraintCases.ReadyForPickup_RejectsFulfilledLoanIdAsync(_factory.Services, sqlite: true);

    [Fact]
    public Task Completed_RejectsMissingFulfilledLoanId()
        => ReservationCheckConstraintCases.Completed_RejectsMissingFulfilledLoanIdAsync(_factory.Services, sqlite: true);

    [Fact]
    public Task Completed_RejectsMutuallyExclusiveCancelledTimestamp()
        => ReservationCheckConstraintCases.Completed_RejectsMutuallyExclusiveCancelledTimestampAsync(_factory.Services, sqlite: true);

    [Fact]
    public Task Cancelled_RejectsOperationalBookCopyId()
        => ReservationCheckConstraintCases.Cancelled_RejectsOperationalBookCopyIdAsync(_factory.Services, sqlite: true);

    [Fact]
    public Task Expired_RejectsMutuallyExclusiveCompletedTimestamp()
        => ReservationCheckConstraintCases.Expired_RejectsMutuallyExclusiveCompletedTimestampAsync(_factory.Services, sqlite: true);

    [Fact]
    public Task AssignedBookCopyId_RejectsPendingWithHistoricalCopy()
        => ReservationCheckConstraintCases.AssignedBookCopyId_RejectsPendingWithHistoricalCopyAsync(_factory.Services, sqlite: true);

    [Fact]
    public Task StatusColumns_RejectsPendingWithBookCopyId()
        => ReservationCheckConstraintCases.StatusColumns_RejectsPendingWithBookCopyIdAsync(_factory.Services, sqlite: true);
}

internal static class ReservationCheckConstraintCases
{
    public static async Task StatusDomain_RejectsInvalidStatusAsync(IServiceProvider services, bool sqlite)
    {
        var seed = await SeedAsync(services);
        var now = FormatUtc(DateTime.UtcNow);
        await AssertInsertRejectedAsync(
            services,
            sqlite,
            $"""
            INSERT INTO Reservations
            (Id, MemberId, BookId, Status, QueueTicket, ReservedAtUtc, CreatedAtUtc, CreatedByUserId{(sqlite ? ", RowVersion" : "")})
            VALUES ({Guid.NewGuid()}, {seed.MemberId}, {seed.BookId}, 'InvalidStatus', 1, {now}, {now}, {seed.CreatedByUserId}{(sqlite ? ", x'01'" : "")})
            """);
    }

    public static async Task Pending_RejectsFulfilledLoanIdAsync(IServiceProvider services, bool sqlite)
    {
        var seed = await SeedAsync(services);
        var now = FormatUtc(DateTime.UtcNow);
        await AssertInsertRejectedAsync(
            services,
            sqlite,
            $"""
            INSERT INTO Reservations
            (Id, MemberId, BookId, Status, QueueTicket, ReservedAtUtc, CreatedAtUtc, CreatedByUserId, FulfilledLoanId{(sqlite ? ", RowVersion" : "")})
            VALUES ({Guid.NewGuid()}, {seed.MemberId}, {seed.BookId}, 'Pending', 1, {now}, {now}, {seed.CreatedByUserId}, {Guid.NewGuid()}{(sqlite ? ", x'01'" : "")})
            """);
    }

    public static async Task Pending_RejectsTerminalCompletedTimestampAsync(IServiceProvider services, bool sqlite)
    {
        var seed = await SeedAsync(services);
        var now = FormatUtc(DateTime.UtcNow);
        await AssertInsertRejectedAsync(
            services,
            sqlite,
            $"""
            INSERT INTO Reservations
            (Id, MemberId, BookId, Status, QueueTicket, ReservedAtUtc, CreatedAtUtc, CreatedByUserId, CompletedAtUtc{(sqlite ? ", RowVersion" : "")})
            VALUES ({Guid.NewGuid()}, {seed.MemberId}, {seed.BookId}, 'Pending', 1, {now}, {now}, {seed.CreatedByUserId}, {now}{(sqlite ? ", x'01'" : "")})
            """);
    }

    public static async Task ReadyForPickup_RejectsMissingBookCopyIdAsync(IServiceProvider services, bool sqlite)
    {
        var seed = await SeedAsync(services);
        var now = FormatUtc(DateTime.UtcNow);
        await AssertInsertRejectedAsync(
            services,
            sqlite,
            $"""
            INSERT INTO Reservations
            (Id, MemberId, BookId, Status, QueueTicket, ReservedAtUtc, CreatedAtUtc, CreatedByUserId,
             ReadyAtUtc, PickupDeadlineUtc{(sqlite ? ", RowVersion" : "")})
            VALUES ({Guid.NewGuid()}, {seed.MemberId}, {seed.BookId}, 'ReadyForPickup', 1, {now}, {now}, {seed.CreatedByUserId},
                    {now}, {now}{(sqlite ? ", x'01'" : "")})
            """);
    }

    public static async Task ReadyForPickup_RejectsFulfilledLoanIdAsync(IServiceProvider services, bool sqlite)
    {
        var seed = await SeedAsync(services);
        var now = FormatUtc(DateTime.UtcNow);
        await AssertInsertRejectedAsync(
            services,
            sqlite,
            $"""
            INSERT INTO Reservations
            (Id, MemberId, BookId, BookCopyId, AssignedBookCopyId, Status, QueueTicket, ReservedAtUtc, CreatedAtUtc, CreatedByUserId,
             ReadyAtUtc, PickupDeadlineUtc, FulfilledLoanId{(sqlite ? ", RowVersion" : "")})
            VALUES ({Guid.NewGuid()}, {seed.MemberId}, {seed.BookId}, {seed.CopyId}, {seed.CopyId}, 'ReadyForPickup', 1, {now}, {now}, {seed.CreatedByUserId},
                    {now}, {now}, {Guid.NewGuid()}{(sqlite ? ", x'01'" : "")})
            """);
    }

    public static async Task Completed_RejectsMissingFulfilledLoanIdAsync(IServiceProvider services, bool sqlite)
    {
        var seed = await SeedAsync(services);
        var now = FormatUtc(DateTime.UtcNow);
        await AssertInsertRejectedAsync(
            services,
            sqlite,
            $"""
            INSERT INTO Reservations
            (Id, MemberId, BookId, BookCopyId, Status, QueueTicket, ReservedAtUtc, CreatedAtUtc, CreatedByUserId, CompletedAtUtc{(sqlite ? ", RowVersion" : "")})
            VALUES ({Guid.NewGuid()}, {seed.MemberId}, {seed.BookId}, {seed.CopyId}, 'Completed', 1, {now}, {now}, {seed.CreatedByUserId}, {now}{(sqlite ? ", x'01'" : "")})
            """);
    }

    public static async Task Completed_RejectsMutuallyExclusiveCancelledTimestampAsync(IServiceProvider services, bool sqlite)
    {
        var seed = await SeedAsync(services);
        var now = FormatUtc(DateTime.UtcNow);
        await AssertInsertRejectedAsync(
            services,
            sqlite,
            $"""
            INSERT INTO Reservations
            (Id, MemberId, BookId, BookCopyId, Status, QueueTicket, ReservedAtUtc, CreatedAtUtc, CreatedByUserId,
             CompletedAtUtc, CancelledAtUtc, FulfilledLoanId{(sqlite ? ", RowVersion" : "")})
            VALUES ({Guid.NewGuid()}, {seed.MemberId}, {seed.BookId}, {seed.CopyId}, 'Completed', 1, {now}, {now}, {seed.CreatedByUserId},
                    {now}, {now}, {Guid.NewGuid()}{(sqlite ? ", x'01'" : "")})
            """);
    }

    public static async Task Cancelled_RejectsOperationalBookCopyIdAsync(IServiceProvider services, bool sqlite)
    {
        var seed = await SeedAsync(services);
        var now = FormatUtc(DateTime.UtcNow);
        await AssertInsertRejectedAsync(
            services,
            sqlite,
            $"""
            INSERT INTO Reservations
            (Id, MemberId, BookId, BookCopyId, Status, QueueTicket, ReservedAtUtc, CreatedAtUtc, CreatedByUserId,
             CancelledAtUtc, CancelledBy{(sqlite ? ", RowVersion" : "")})
            VALUES ({Guid.NewGuid()}, {seed.MemberId}, {seed.BookId}, {seed.CopyId}, 'Cancelled', 1, {now}, {now}, {seed.CreatedByUserId},
                    {now}, 'Staff'{(sqlite ? ", x'01'" : "")})
            """);
    }

    public static async Task Expired_RejectsMutuallyExclusiveCompletedTimestampAsync(IServiceProvider services, bool sqlite)
    {
        var seed = await SeedAsync(services);
        var now = FormatUtc(DateTime.UtcNow);
        await AssertInsertRejectedAsync(
            services,
            sqlite,
            $"""
            INSERT INTO Reservations
            (Id, MemberId, BookId, Status, QueueTicket, ReservedAtUtc, CreatedAtUtc, CreatedByUserId,
             ExpiredAtUtc, CompletedAtUtc{(sqlite ? ", RowVersion" : "")})
            VALUES ({Guid.NewGuid()}, {seed.MemberId}, {seed.BookId}, 'Expired', 1, {now}, {now}, {seed.CreatedByUserId},
                    {now}, {now}{(sqlite ? ", x'01'" : "")})
            """);
    }

    public static async Task AssignedBookCopyId_RejectsPendingWithHistoricalCopyAsync(IServiceProvider services, bool sqlite)
    {
        var seed = await SeedAsync(services);
        var now = FormatUtc(DateTime.UtcNow);
        await AssertInsertRejectedAsync(
            services,
            sqlite,
            $"""
            INSERT INTO Reservations
            (Id, MemberId, BookId, AssignedBookCopyId, Status, QueueTicket, ReservedAtUtc, CreatedAtUtc, CreatedByUserId{(sqlite ? ", RowVersion" : "")})
            VALUES ({Guid.NewGuid()}, {seed.MemberId}, {seed.BookId}, {seed.CopyId}, 'Pending', 1, {now}, {now}, {seed.CreatedByUserId}{(sqlite ? ", x'01'" : "")})
            """);
    }

    public static async Task StatusColumns_RejectsPendingWithBookCopyIdAsync(IServiceProvider services, bool sqlite)
    {
        var seed = await SeedAsync(services);
        var now = FormatUtc(DateTime.UtcNow);
        await AssertInsertRejectedAsync(
            services,
            sqlite,
            $"""
            INSERT INTO Reservations
            (Id, MemberId, BookId, BookCopyId, Status, QueueTicket, ReservedAtUtc, CreatedAtUtc, CreatedByUserId{(sqlite ? ", RowVersion" : "")})
            VALUES ({Guid.NewGuid()}, {seed.MemberId}, {seed.BookId}, {seed.CopyId}, 'Pending', 1, {now}, {now}, {seed.CreatedByUserId}{(sqlite ? ", x'01'" : "")})
            """);
    }

    private static async Task<Seed> SeedAsync(IServiceProvider services)
    {
        using var scope = services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<LibravoxenDbContext>();
        var seed = await ReservationTestSeed.SeedAsync(db, bookCount: 1);
        return new Seed(seed.Member.Id, seed.Books[0].Id, seed.Copies[0].Id, seed.CreatedByUserId);
    }

    private static async Task AssertInsertRejectedAsync(IServiceProvider services, bool sqlite, string sql)
    {
        using var scope = services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<LibravoxenDbContext>();
        _ = sqlite;
        var ex = await Assert.ThrowsAnyAsync<Exception>(() => db.Database.ExecuteSqlRawAsync(sql));
        AssertDoesNotLookLikeApplicationValidation(ex);
    }

    private static void AssertDoesNotLookLikeApplicationValidation(Exception ex)
    {
        var message = ex.ToString();
        Assert.DoesNotContain("ValidationException", message, StringComparison.Ordinal);
    }

    private static string FormatUtc(DateTime utc) =>
        $"'{utc.ToUniversalTime():yyyy-MM-dd HH:mm:ss.fff}'";

    private readonly record struct Seed(Guid MemberId, Guid BookId, Guid CopyId, Guid CreatedByUserId);
}