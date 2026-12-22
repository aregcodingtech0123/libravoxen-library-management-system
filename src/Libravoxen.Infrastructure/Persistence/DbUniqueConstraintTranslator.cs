using Libravoxen.Application.Common.Exceptions;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace Libravoxen.Infrastructure.Persistence;

/// <summary>
/// Maps provider-specific persistence failures to Application-layer conflict exceptions.
/// </summary>
internal static class DbUniqueConstraintTranslator
{
    private const string BooksIsbnIndex = "IX_Books_Isbn";
    private const string BookCopiesBarcodeIndex = "IX_BookCopies_Barcode";
    private const string MembersMemberNumberIndex = "IX_Members_MemberNumber";
    private const string MembersEmailIndex = "IX_Members_Email";
    private const string LoansBookCopyActiveIndex = "IX_Loans_BookCopyId_Active";
    internal const string MaxActiveLoansPerMemberMarker = "MAX_ACTIVE_LOANS_PER_MEMBER";

    public static ConflictException? TryCreateConflictException(DbUpdateException exception)
    {
        var sqlite = FindSqliteException(exception);
        var sqliteMessage = sqlite?.Message ?? exception.Message;

        if (IsMaxActiveLoansPerMemberTriggerViolation(sqlite, sqliteMessage))
        {
            return new ConflictException(
                Libravoxen.Application.Loans.LoanService.MaxActiveLoansPerMemberMessage,
                exception);
        }

        if (!IsSqliteUniqueConstraintViolation(exception))
        {
            return null;
        }

        if (sqliteMessage.Contains(BooksIsbnIndex, StringComparison.OrdinalIgnoreCase)
            || sqliteMessage.Contains("Books.Isbn", StringComparison.OrdinalIgnoreCase))
        {
            return new ConflictException("A book with this ISBN already exists.", exception);
        }

        if (sqliteMessage.Contains(BookCopiesBarcodeIndex, StringComparison.OrdinalIgnoreCase)
            || sqliteMessage.Contains("BookCopies.Barcode", StringComparison.OrdinalIgnoreCase))
        {
            return new ConflictException("A copy with this barcode already exists.", exception);
        }

        if (sqliteMessage.Contains(MembersMemberNumberIndex, StringComparison.OrdinalIgnoreCase)
            || sqliteMessage.Contains("Members.MemberNumber", StringComparison.OrdinalIgnoreCase))
        {
            return new ConflictException("A member with this member number already exists.", exception);
        }

        if (sqliteMessage.Contains(MembersEmailIndex, StringComparison.OrdinalIgnoreCase)
            || sqliteMessage.Contains("Members.Email", StringComparison.OrdinalIgnoreCase))
        {
            return new ConflictException("A member with this email already exists.", exception);
        }

        if (IsActiveLoanBookCopyUniqueViolation(sqliteMessage))
        {
            return new ConflictException("This copy is already on loan.", exception);
        }

        return null;
    }

    private static bool IsMaxActiveLoansPerMemberTriggerViolation(SqliteException? sqlite, string sqliteMessage)
    {
        if (sqlite is null)
        {
            return false;
        }

        const int sqliteConstraint = 19;

        return (int)sqlite.SqliteErrorCode == sqliteConstraint
            && sqliteMessage.Contains(MaxActiveLoansPerMemberMarker, StringComparison.Ordinal);
    }

    private static bool IsActiveLoanBookCopyUniqueViolation(string sqliteMessage)
    {
        if (!sqliteMessage.Contains("UNIQUE", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        return sqliteMessage.Contains(LoansBookCopyActiveIndex, StringComparison.OrdinalIgnoreCase)
            || sqliteMessage.Contains("Loans.BookCopyId", StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsSqliteUniqueConstraintViolation(DbUpdateException exception)
    {
        var sqlite = FindSqliteException(exception);
        if (sqlite is null)
        {
            return false;
        }

        const int sqliteConstraint = 19;

        return (int)sqlite.SqliteErrorCode == sqliteConstraint
            && sqlite.Message.Contains("UNIQUE", StringComparison.OrdinalIgnoreCase);
    }

    private static SqliteException? FindSqliteException(Exception exception)
    {
        for (var current = exception; current is not null; current = current.InnerException)
        {
            if (current is SqliteException sqlite)
            {
                return sqlite;
            }
        }

        return null;
    }
}