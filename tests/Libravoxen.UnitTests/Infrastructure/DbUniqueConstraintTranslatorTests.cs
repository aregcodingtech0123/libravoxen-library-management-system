using Libravoxen.Application.Common.Exceptions;
using Libravoxen.Infrastructure.Persistence;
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
    public void TryCreateConflictException_WhenUnknownUniqueConstraint_ReturnsNull()
    {
        var dbUpdate = CreateDbUpdateException(
            new SqliteException("SQLite Error 19: 'UNIQUE constraint failed: OtherTable.Column'.", 19));

        var conflict = DbUniqueConstraintTranslator.TryCreateConflictException(dbUpdate);

        Assert.Null(conflict);
    }

    private static DbUpdateException CreateDbUpdateException(SqliteException sqliteException) =>
        new("Save failed.", sqliteException);
}