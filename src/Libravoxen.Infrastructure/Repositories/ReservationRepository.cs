using System.Data;
using Libravoxen.Application.Common.Exceptions;
using Libravoxen.Application.Reservations;
using Libravoxen.Domain.Entities;
using Libravoxen.Domain.Reservations;
using Libravoxen.Infrastructure.Persistence;
using Microsoft.Data.SqlClient;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace Libravoxen.Infrastructure.Repositories;

public class ReservationRepository(
    LibravoxenDbContext dbContext,
    TimeProvider timeProvider,
    IReservationCreateGate createGate) : IReservationRepository
{
    public const int MaxTransientRetries = 5;

    public async Task<Reservation> CreatePendingReservationAsync(
        Guid memberId,
        Guid bookId,
        Guid createdByUserId,
        CancellationToken cancellationToken = default)
    {
        Exception? lastTransient = null;

        for (var attempt = 1; attempt <= MaxTransientRetries; attempt++)
        {
            await createGate.WaitBeforeMemberLockAsync(cancellationToken);

            try
            {
                dbContext.ChangeTracker.Clear();
                var strategy = dbContext.Database.CreateExecutionStrategy();
                return await strategy.ExecuteAsync(
                    async () => await CreatePendingReservationOnceAsync(
                        memberId,
                        bookId,
                        createdByUserId,
                        cancellationToken));
            }
            catch (Exception ex) when (IsTransientRetryable(ex) && attempt < MaxTransientRetries)
            {
                lastTransient = ex;
                await Task.Delay(TimeSpan.FromMilliseconds(25 * attempt), cancellationToken);
            }
            catch (Exception ex) when (IsTransientRetryable(ex))
            {
                lastTransient = ex;
                break;
            }
        }

        throw new TransientPersistenceException(
            "Could not complete the reservation due to transient database contention.",
            lastTransient!);
    }

    public Task<int> CountActiveReservationsForMemberAsync(
        Guid memberId,
        CancellationToken cancellationToken = default) =>
        dbContext.Reservations.CountAsync(
            r => r.MemberId == memberId
                 && (r.Status == ReservationStatus.Pending || r.Status == ReservationStatus.ReadyForPickup),
            cancellationToken);

    public Task<Reservation?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        dbContext.Reservations.FirstOrDefaultAsync(r => r.Id == id, cancellationToken);

    public Task<bool> HasReservationsForBookAsync(Guid bookId, CancellationToken cancellationToken = default) =>
        dbContext.Reservations.AnyAsync(r => r.BookId == bookId, cancellationToken);

    public Task<bool> HasReservationsForBookCopyAsync(Guid bookCopyId, CancellationToken cancellationToken = default) =>
        dbContext.Reservations.AnyAsync(
            r => r.BookCopyId == bookCopyId || r.AssignedBookCopyId == bookCopyId,
            cancellationToken);

    public async Task PromoteToReadyForPickupAsync(
        Guid reservationId,
        Guid bookCopyId,
        DateTime readyAtUtc,
        CancellationToken cancellationToken = default)
    {
        var reservation = await GetRequiredAsync(reservationId, cancellationToken);
        var from = reservation.Status;
        var assignedBefore = reservation.AssignedBookCopyId;
        if (assignedBefore.HasValue && assignedBefore.Value != bookCopyId)
        {
            throw new ValidationException(
                "AssignedBookCopyId cannot be changed or cleared after it has been set.");
        }

        reservation.Status = ReservationStatus.ReadyForPickup;
        reservation.BookCopyId = bookCopyId;
        if (assignedBefore is null)
        {
            reservation.AssignedBookCopyId = bookCopyId;
        }

        reservation.ReadyAtUtc = readyAtUtc;
        reservation.PickupDeadlineUtc = PickupDeadlineCalculator.FromReadyAtUtc(readyAtUtc);
        ReservationTransitionValidator.ValidateTransition(
            reservation,
            from,
            reservation.Status,
            assignedBefore);
        RotateSqliteToken(reservation);
        await dbContext.SaveChangesWithConflictTranslationAsync(cancellationToken);
    }

    public async Task CancelAsync(
        Guid reservationId,
        string cancelledBy,
        Guid? cancelledByUserId,
        string? cancellationReason,
        DateTime cancelledAtUtc,
        CancellationToken cancellationToken = default)
    {
        var reservation = await GetRequiredAsync(reservationId, cancellationToken);
        var from = reservation.Status;
        var assignedBefore = reservation.AssignedBookCopyId;
        reservation.Status = ReservationStatus.Cancelled;
        reservation.BookCopyId = null;
        reservation.CancelledAtUtc = cancelledAtUtc;
        reservation.CancelledBy = cancelledBy;
        reservation.CancelledByUserId = cancelledByUserId;
        reservation.CancellationReason = cancellationReason;
        ReservationTransitionValidator.ValidateTransition(
            reservation,
            from,
            reservation.Status,
            assignedBefore);
        RotateSqliteToken(reservation);
        await dbContext.SaveChangesWithConflictTranslationAsync(cancellationToken);
    }

    public async Task ExpireAsync(
        Guid reservationId,
        Guid? expiredByUserId,
        DateTime expiredAtUtc,
        CancellationToken cancellationToken = default)
    {
        var reservation = await GetRequiredAsync(reservationId, cancellationToken);
        if (reservation.Status == ReservationStatus.Expired)
        {
            return;
        }

        var from = reservation.Status;
        var assignedBefore = reservation.AssignedBookCopyId;
        reservation.Status = ReservationStatus.Expired;
        reservation.BookCopyId = null;
        reservation.ExpiredAtUtc = expiredAtUtc;
        reservation.ExpiredByUserId = expiredByUserId;
        ReservationTransitionValidator.ValidateTransition(
            reservation,
            from,
            reservation.Status,
            assignedBefore);
        RotateSqliteToken(reservation);
        await dbContext.SaveChangesWithConflictTranslationAsync(cancellationToken);
    }

    public async Task CancelAllActiveForMemberAsync(
        Guid memberId,
        DateTime cancelledAtUtc,
        CancellationToken cancellationToken = default)
    {
        var strategy = dbContext.Database.CreateExecutionStrategy();
        await strategy.ExecuteAsync(async () =>
        {
            await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);
            try
            {
                var active = await dbContext.Reservations
                    .Where(r => r.MemberId == memberId
                                && (r.Status == ReservationStatus.Pending
                                    || r.Status == ReservationStatus.ReadyForPickup))
                    .ToListAsync(cancellationToken);

                foreach (var reservation in active)
                {
                    var from = reservation.Status;
                    var assignedBefore = reservation.AssignedBookCopyId;
                    reservation.Status = ReservationStatus.Cancelled;
                    reservation.BookCopyId = null;
                    reservation.CancelledAtUtc = cancelledAtUtc;
                    reservation.CancelledBy = ReservationTransitionValidator.SystemActor;
                    reservation.CancelledByUserId = null;
                    reservation.CancellationReason = "MemberDeactivated";
                    ReservationTransitionValidator.ValidateTransition(
                        reservation,
                        from,
                        reservation.Status,
                        assignedBefore);
                    RotateSqliteToken(reservation);
                }

                await dbContext.SaveChangesWithConflictTranslationAsync(cancellationToken);
                await transaction.CommitAsync(cancellationToken);
            }
            catch
            {
                await transaction.RollbackAsync(cancellationToken);
                dbContext.ChangeTracker.Clear();
                throw;
            }
        });
    }

    private async Task<Reservation> CreatePendingReservationOnceAsync(
        Guid memberId,
        Guid bookId,
        Guid createdByUserId,
        CancellationToken cancellationToken)
    {
        await using var transaction = await BeginCreateTransactionAsync(cancellationToken);
        try
        {
            await AcquireMemberLockAsync(memberId, cancellationToken);

            var activeCount = await CountActiveReservationsForMemberAsync(memberId, cancellationToken);
            if (activeCount >= 3)
            {
                throw new ConflictException(ReservationMessages.MaxActiveReservationsPerMember);
            }

            var ticket = await AllocateQueueTicketAsync(bookId, cancellationToken);
            var now = timeProvider.GetUtcNow().UtcDateTime;
            var reservation = new Reservation
            {
                Id = Guid.NewGuid(),
                MemberId = memberId,
                BookId = bookId,
                Status = ReservationStatus.Pending,
                QueueTicket = ticket,
                ReservedAtUtc = now,
                CreatedAtUtc = now,
                CreatedByUserId = createdByUserId
            };

            ReservationTransitionValidator.ValidateCreate(reservation);
            if (dbContext.Database.IsSqlite())
            {
                ReservationConcurrency.InitializeToken(reservation);
            }

            dbContext.Reservations.Add(reservation);
            await dbContext.SaveChangesWithConflictTranslationAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return reservation;
        }
        catch
        {
            await transaction.RollbackAsync(cancellationToken);
            dbContext.ChangeTracker.Clear();
            throw;
        }
    }

    private async Task<IDbContextTransaction> BeginCreateTransactionAsync(CancellationToken cancellationToken)
    {
        if (dbContext.Database.IsSqlite())
        {
            var connection = (SqliteConnection)dbContext.Database.GetDbConnection();
            if (connection.State != ConnectionState.Open)
            {
                await connection.OpenAsync(cancellationToken);
            }

            var sqliteTransaction = (SqliteTransaction)await connection.BeginTransactionAsync(
                IsolationLevel.Serializable,
                cancellationToken);
            return await dbContext.Database.UseTransactionAsync(sqliteTransaction, cancellationToken)
                ?? throw new InvalidOperationException("Could not attach the SQLite create transaction.");
        }

        return await dbContext.Database.BeginTransactionAsync(cancellationToken);
    }

    private async Task AcquireMemberLockAsync(Guid memberId, CancellationToken cancellationToken)
    {
        if (!dbContext.Database.IsSqlServer())
        {
            return;
        }

        await dbContext.Database.ExecuteSqlInterpolatedAsync(
            $"SELECT 1 FROM Members WITH (UPDLOCK, HOLDLOCK) WHERE Id = {memberId}",
            cancellationToken);
    }

    private async Task<long> AllocateQueueTicketAsync(Guid bookId, CancellationToken cancellationToken)
    {
        await EnsureCounterRowAsync(bookId, cancellationToken);
        return await IncrementTicketAsync(bookId, cancellationToken);
    }

    private async Task EnsureCounterRowAsync(Guid bookId, CancellationToken cancellationToken)
    {
        try
        {
            if (dbContext.Database.IsSqlServer())
            {
                await dbContext.Database.ExecuteSqlInterpolatedAsync(
                    $"""
                    INSERT INTO BookReservationCounters (BookId, NextTicket)
                    SELECT {bookId}, 1
                    WHERE NOT EXISTS (
                        SELECT 1 FROM BookReservationCounters WITH (UPDLOCK, HOLDLOCK) WHERE BookId = {bookId})
                    """,
                    cancellationToken);
                return;
            }

            await dbContext.Database.ExecuteSqlInterpolatedAsync(
                $"""
                INSERT INTO BookReservationCounters (BookId, NextTicket)
                SELECT {bookId}, 1
                WHERE NOT EXISTS (SELECT 1 FROM BookReservationCounters WHERE BookId = {bookId})
                """,
                cancellationToken);
        }
        catch (Exception ex) when (ReservationCounterInitRace.IsMatch(ex))
        {
            throw;
        }
    }

    private async Task<long> IncrementTicketAsync(Guid bookId, CancellationToken cancellationToken)
    {
        var connection = dbContext.Database.GetDbConnection();
        if (connection.State != ConnectionState.Open)
        {
            await connection.OpenAsync(cancellationToken);
        }

        await using var command = connection.CreateCommand();
        command.Transaction = dbContext.Database.CurrentTransaction?.GetDbTransaction();
        var parameter = command.CreateParameter();
        parameter.ParameterName = "@id";
        parameter.Value = bookId;
        command.Parameters.Add(parameter);

        if (dbContext.Database.IsSqlServer())
        {
            command.CommandText = """
                UPDATE BookReservationCounters
                SET NextTicket = NextTicket + 1
                OUTPUT inserted.NextTicket - 1
                WHERE BookId = @id
                """;
        }
        else
        {
            command.CommandText = """
                UPDATE BookReservationCounters
                SET NextTicket = NextTicket + 1
                WHERE BookId = @id
                RETURNING (NextTicket - 1)
                """;
        }

        var result = await command.ExecuteScalarAsync(cancellationToken);
        if (result is null or DBNull)
        {
            throw new InvalidOperationException("Queue ticket allocation did not return a ticket.");
        }

        return Convert.ToInt64(result);
    }

    private async Task<Reservation> GetRequiredAsync(Guid id, CancellationToken cancellationToken)
    {
        var reservation = await GetByIdAsync(id, cancellationToken);
        return reservation ?? throw new NotFoundException($"Reservation '{id}' was not found.");
    }

    private void RotateSqliteToken(Reservation reservation)
    {
        if (dbContext.Database.IsSqlite())
        {
            ReservationConcurrency.RefreshToken(reservation);
        }
    }

    private static bool IsTransientRetryable(Exception exception)
    {
        if (ReservationCounterInitRace.IsMatch(exception))
        {
            return true;
        }

        for (var current = exception; current is not null; current = current.InnerException)
        {
            if (current is SqliteException sqlite
                && ((int)sqlite.SqliteErrorCode == 5 || (int)sqlite.SqliteExtendedErrorCode == 517))
            {
                return true;
            }

            if (current is SqlException sql && sql.Number == 1205)
            {
                return true;
            }
        }

        return false;
    }
}
