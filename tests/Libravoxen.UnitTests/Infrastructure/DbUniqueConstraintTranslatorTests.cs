using Libravoxen.Application.Common.Exceptions;
using Libravoxen.Infrastructure.Persistence;
using Microsoft.Data.SqlClient;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace Libravoxen.UnitTests.Infrastructure;

public class DbUniqueConstraintTranslatorTests
{
    [Fact]
    public void TryCreateConflictException_WhenBooksIsbnUniqueViolation_ReturnsConflictWithInnerException()
    {
        var dbUpdate = CreateDbUpdateException(
            new SqliteException("SQLite Error 19: 'UNIQUE constraint failed: Books.Isbn'.", 19));

        var conflict = DbUniqueConstraintTranslator.TryCreateConflictException(dbUpdate);

        Assert.NotNull(conflict);
        Assert.Contains("ISBN", conflict.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Same(dbUpdate, conflict.InnerException);
    }

    [Fact]
    public void TryCreateConflictException_WhenBookCopiesBarcodeUniqueViolation_ReturnsConflictWithInnerException()
    {
        var dbUpdate = CreateDbUpdateException(
            new SqliteException("SQLite Error 19: 'UNIQUE constraint failed: BookCopies.Barcode'.", 19));

        var conflict = DbUniqueConstraintTranslator.TryCreateConflictException(dbUpdate);

        Assert.NotNull(conflict);
        Assert.Contains("barcode", conflict.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Same(dbUpdate, conflict.InnerException);
    }

    [Fact]
    public void TryCreateConflictException_WhenForeignKeyConstraint_ReturnsNull()
    {
        var dbUpdate = CreateDbUpdateException(
            new SqliteException("SQLite Error 19: 'FOREIGN KEY constraint failed'.", 19));

        var conflict = DbUniqueConstraintTranslator.TryCreateConflictException(dbUpdate);

        Assert.Null(conflict);
    }

    [Fact]
    public void TryCreateConflictException_WhenMembersMemberNumberUniqueViolation_ReturnsConflict()
    {
        var dbUpdate = CreateDbUpdateException(
            new SqliteException("SQLite Error 19: 'UNIQUE constraint failed: Members.MemberNumber'.", 19));

        var conflict = DbUniqueConstraintTranslator.TryCreateConflictException(dbUpdate);

        Assert.NotNull(conflict);
        Assert.Contains("member number", conflict.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void TryCreateConflictException_WhenMembersEmailUniqueViolation_ReturnsConflict()
    {
        var dbUpdate = CreateDbUpdateException(
            new SqliteException("SQLite Error 19: 'UNIQUE constraint failed: Members.Email'.", 19));

        var conflict = DbUniqueConstraintTranslator.TryCreateConflictException(dbUpdate);

        Assert.NotNull(conflict);
        Assert.Contains("email", conflict.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void TryCreateConflictException_WhenActiveLoanBookCopyUniqueViolation_ReturnsConflict()
    {
        var dbUpdate = CreateDbUpdateException(
            new SqliteException("SQLite Error 19: 'UNIQUE constraint failed: Loans.BookCopyId'.", 19));

        var conflict = DbUniqueConstraintTranslator.TryCreateConflictException(dbUpdate);

        Assert.NotNull(conflict);
        Assert.Contains("on loan", conflict.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Same(dbUpdate, conflict.InnerException);
    }

    [Fact]
    public void TryCreateConflictException_WhenMaxActiveLoansTriggerViolation_ReturnsConflict()
    {
        var dbUpdate = CreateDbUpdateException(
            new SqliteException("SQLite Error 19: 'MAX_ACTIVE_LOANS_PER_MEMBER'.", 19));

        var conflict = DbUniqueConstraintTranslator.TryCreateConflictException(dbUpdate);

        Assert.NotNull(conflict);
        Assert.Contains("maximum of 5 active loans", conflict.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Same(dbUpdate, conflict.InnerException);
    }

    [Fact]
    public void TryCreateConflictException_WhenSqlServerActiveLoanUniqueViolation_ReturnsConflict()
    {
        var sql = SqlExceptionTestFactory.Create(
            2601,
            "Cannot insert duplicate key row in object 'dbo.Loans' with unique index 'IX_Loans_BookCopyId_Active'.");
        var dbUpdate = CreateDbUpdateException(sql);

        var conflict = DbUniqueConstraintTranslator.TryCreateConflictException(dbUpdate);

        Assert.NotNull(conflict);
        Assert.Contains("on loan", conflict.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void TryCreateConflictException_WhenMaxActiveReservationsTrigger_ReturnsConflict()
    {
        var dbUpdate = CreateDbUpdateException(
            new SqliteException("SQLite Error 19: 'MAX_ACTIVE_RESERVATIONS_PER_MEMBER'.", 19));

        var conflict = DbUniqueConstraintTranslator.TryCreateConflictException(dbUpdate);

        Assert.NotNull(conflict);
        Assert.Contains("maximum of 3 active reservations", conflict.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void TryCreateConflictException_WhenSqlServerMaxActiveReservationsTrigger_ReturnsConflict()
    {
        var sql = SqlExceptionTestFactory.Create(51000, "MAX_ACTIVE_RESERVATIONS_PER_MEMBER");
        var dbUpdate = CreateDbUpdateException(sql);

        var conflict = DbUniqueConstraintTranslator.TryCreateConflictException(dbUpdate);

        Assert.NotNull(conflict);
        Assert.Contains("maximum of 3 active reservations", conflict.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void TryCreateConflictException_WhenSqlServerMaxActiveLoansTrigger_ReturnsConflict()
    {
        var sql = SqlExceptionTestFactory.Create(51000, "MAX_ACTIVE_LOANS_PER_MEMBER");
        var dbUpdate = CreateDbUpdateException(sql);

        var conflict = DbUniqueConstraintTranslator.TryCreateConflictException(dbUpdate);

        Assert.NotNull(conflict);
        Assert.Contains("maximum of 5 active loans", conflict.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void TryCreateConflictException_WhenSqlServerForeignKey_ReturnsNull()
    {
        var sql = SqlExceptionTestFactory.Create(547, "FOREIGN KEY constraint failed");
        var dbUpdate = CreateDbUpdateException(sql);

        var conflict = DbUniqueConstraintTranslator.TryCreateConflictException(dbUpdate);

        Assert.Null(conflict);
    }

    [Fact]
    public void TryCreateConflictException_WhenUnknownUniqueConstraint_ReturnsNull()
    {
        var dbUpdate = CreateDbUpdateException(
            new SqliteException("SQLite Error 19: 'UNIQUE constraint failed: OtherTable.Column'.", 19));

        var conflict = DbUniqueConstraintTranslator.TryCreateConflictException(dbUpdate);

        Assert.Null(conflict);
    }

    private static DbUpdateException CreateDbUpdateException(Exception databaseException) =>
        new("Save failed.", databaseException);
}