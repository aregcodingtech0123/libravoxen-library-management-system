using Libravoxen.Application.Common.Exceptions;
using Microsoft.Data.SqlClient;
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
    private const string ReservationsMemberBookActiveIndex = "IX_Reservations_Member_Book_Active";
    private const string ReservationsBookCopyReadyIndex = "IX_Reservations_BookCopy_Ready";
    private const string ReservationsBookQueueTicketIndex = "IX_Reservations_Book_QueueTicket";
    private const string ReservationsFulfilledLoanIndex = "IX_Reservations_FulfilledLoanId";
    internal const string MaxActiveLoansPerMemberMarker = "MAX_ACTIVE_LOANS_PER_MEMBER";
    internal const string MaxActiveReservationsPerMemberMarker = "MAX_ACTIVE_RESERVATIONS_PER_MEMBER";

    private const int SqlServerUniqueViolation = 2627;
    private const int SqlServerUniqueIndexViolation = 2601;
    private const int SqlServerMaxActiveLoansTrigger = 51000;

    public static ConflictException? TryCreateConflictException(DbUpdateException exception)
    {
        var message = exception.InnerException?.Message ?? exception.Message;

        if (IsMaxActiveLoansPerMemberTriggerViolation(exception, message))
        {
            return new ConflictException(
                Libravoxen.Application.Loans.LoanService.MaxActiveLoansPerMemberMessage,
                exception);
        }

        if (IsMaxActiveReservationsPerMemberTriggerViolation(exception, message))
        {
            return new ConflictException(
                Libravoxen.Application.Reservations.ReservationMessages.MaxActiveReservationsPerMember,
                exception);
        }

        if (TryMapSqlServerUniqueViolation(exception, message, out var sqlServerConflict))
        {
            return sqlServerConflict;
        }

        if (!IsSqliteUniqueConstraintViolation(exception))
        {
            return null;
        }

        var sqliteMessage = FindSqliteException(exception)?.Message ?? message;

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

        var reservationConflict = MapReservationUniqueConstraintMessage(sqliteMessage, exception);
        if (reservationConflict is not null)
        {
            return reservationConflict;
        }

        return null;
    }

    private static bool TryMapSqlServerUniqueViolation(
        DbUpdateException exception,
        string message,
        out ConflictException? conflict)
    {
        conflict = null;
        var sql = FindSqlException(exception);
        if (sql is null)
        {
            return false;
        }

        if (sql.Number != SqlServerUniqueViolation && sql.Number != SqlServerUniqueIndexViolation)
        {
            return false;
        }

        conflict = MapUniqueConstraintMessage(message, exception);
        return conflict is not null;
    }

    private static ConflictException? MapUniqueConstraintMessage(string message, DbUpdateException exception)
    {
        if (message.Contains(BooksIsbnIndex, StringComparison.OrdinalIgnoreCase)
            || message.Contains("Books.Isbn", StringComparison.OrdinalIgnoreCase))
        {
            return new ConflictException("A book with this ISBN already exists.", exception);
        }

        if (message.Contains(BookCopiesBarcodeIndex, StringComparison.OrdinalIgnoreCase)
            || message.Contains("BookCopies.Barcode", StringComparison.OrdinalIgnoreCase))
        {
            return new ConflictException("A copy with this barcode already exists.", exception);
        }

        if (message.Contains(MembersMemberNumberIndex, StringComparison.OrdinalIgnoreCase)
            || message.Contains("Members.MemberNumber", StringComparison.OrdinalIgnoreCase))
        {
            return new ConflictException("A member with this member number already exists.", exception);
        }

        if (message.Contains(MembersEmailIndex, StringComparison.OrdinalIgnoreCase)
            || message.Contains("Members.Email", StringComparison.OrdinalIgnoreCase))
        {
            return new ConflictException("A member with this email already exists.", exception);
        }

        if (IsActiveLoanBookCopyUniqueViolation(message))
        {
            return new ConflictException("This copy is already on loan.", exception);
        }

        return MapReservationUniqueConstraintMessage(message, exception);
    }

    private static ConflictException? MapReservationUniqueConstraintMessage(string message, DbUpdateException exception)
    {
        if (message.Contains(ReservationsMemberBookActiveIndex, StringComparison.OrdinalIgnoreCase)
            || (message.Contains("Reservations", StringComparison.OrdinalIgnoreCase)
                && message.Contains("MemberId", StringComparison.OrdinalIgnoreCase)
                && message.Contains("BookId", StringComparison.OrdinalIgnoreCase)
                && message.Contains("UNIQUE", StringComparison.OrdinalIgnoreCase)))
        {
            return new ConflictException(
                Libravoxen.Application.Reservations.ReservationMessages.DuplicateActiveReservationForTitle,
                exception);
        }

        if (message.Contains(ReservationsBookCopyReadyIndex, StringComparison.OrdinalIgnoreCase))
        {
            return new ConflictException(
                Libravoxen.Application.Reservations.ReservationMessages.DuplicateReadyHoldForCopy,
                exception);
        }

        if (message.Contains(ReservationsBookQueueTicketIndex, StringComparison.OrdinalIgnoreCase)
            || message.Contains("IX_Reservations_Book_QueueTicket", StringComparison.OrdinalIgnoreCase))
        {
            return new ConflictException(
                Libravoxen.Application.Reservations.ReservationMessages.DuplicateQueueTicket,
                exception);
        }

        if (message.Contains(ReservationsFulfilledLoanIndex, StringComparison.OrdinalIgnoreCase))
        {
            return new ConflictException(
                Libravoxen.Application.Reservations.ReservationMessages.DuplicateFulfilledLoan,
                exception);
        }

        return null;
    }

    private static bool IsMaxActiveReservationsPerMemberTriggerViolation(Exception exception, string message)
    {
        if (message.Contains(MaxActiveReservationsPerMemberMarker, StringComparison.Ordinal))
        {
            return true;
        }

        var sql = FindSqlException(exception);
        return sql?.Number == SqlServerMaxActiveLoansTrigger
            && message.Contains(MaxActiveReservationsPerMemberMarker, StringComparison.Ordinal);
    }

    private static bool IsMaxActiveLoansPerMemberTriggerViolation(Exception exception, string message)
    {
        if (message.Contains(MaxActiveLoansPerMemberMarker, StringComparison.Ordinal))
        {
            return true;
        }

        var sql = FindSqlException(exception);
        return sql?.Number == SqlServerMaxActiveLoansTrigger
            && message.Contains(MaxActiveLoansPerMemberMarker, StringComparison.Ordinal);
    }

    private static bool IsActiveLoanBookCopyUniqueViolation(string providerMessage)
    {
        if (!providerMessage.Contains("UNIQUE", StringComparison.OrdinalIgnoreCase)
            && !providerMessage.Contains("duplicate", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        return providerMessage.Contains(LoansBookCopyActiveIndex, StringComparison.OrdinalIgnoreCase)
            || providerMessage.Contains("Loans.BookCopyId", StringComparison.OrdinalIgnoreCase);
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

    private static SqlException? FindSqlException(Exception exception)
    {
        for (var current = exception; current is not null; current = current.InnerException)
        {
            if (current is SqlException sql)
            {
                return sql;
            }
        }

        return null;
    }
}