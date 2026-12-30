using System.Data;
using Libravoxen.Application.Common.Exceptions;
using Libravoxen.Application.Common.Pagination;
using Libravoxen.Application.Common.Transactions;
using Libravoxen.Application.Reservations;
using Libravoxen.Application.Reservations.Dtos;
using Libravoxen.Domain.Entities;
using Libravoxen.Domain.Reservations;
using Libravoxen.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace Libravoxen.Infrastructure.Repositories;

public class ReservationRepository(
    LibravoxenDbContext dbContext,
    TimeProvider timeProvider,
    IReservationCreateGate createGate,
    ILibravoxenTransactionCoordinator transactionCoordinator) : IReservationRepository
{
    public Task<Reservation> CreatePendingReservationAsync(
        Guid memberId,
        Guid bookId,
        Guid createdByUserId,
        CancellationToken cancellationToken = default)
    {
        if (transactionCoordinator.HasActiveTransaction)
        {
            throw new InvalidOperationException(
                "CreatePendingReservationAsync cannot be called inside an active host transaction. "
                + "Use CreatePendingInCurrentTransactionAsync instead.");
        }

        return transactionCoordinator.ExecuteWithTransientRetryAsync(
            ct => CreatePendingInCurrentTransactionAsync(memberId, bookId, createdByUserId, ct),
            beforeAttempt: createGate.WaitBeforeMemberLockAsync,
            useWriteLockIsolation: true,
            cancellationToken: cancellationToken);
    }

    public async Task<Reservation> CreatePendingInCurrentTransactionAsync(
        Guid memberId,
        Guid bookId,
        Guid createdByUserId,
        CancellationToken cancellationToken = default)
    {
        EnsureActiveHostTransaction();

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
        return reservation;
    }

    public Task<int> CountActiveReservationsForMemberAsync(
        Guid memberId,
        CancellationToken cancellationToken = default) =>
        dbContext.Reservations.CountAsync(
            r => r.MemberId == memberId
                 && (r.Status == ReservationStatus.Pending || r.Status == ReservationStatus.ReadyForPickup),
            cancellationToken);

    public Task<Reservation?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        dbContext.Reservations
            .Include(r => r.Member)
            .Include(r => r.Book)
            .FirstOrDefaultAsync(r => r.Id == id, cancellationToken);

    public async Task<PagedList<Reservation>> ListAsync(
        ReservationListFilter filter,
        int skip,
        int take,
        CancellationToken cancellationToken = default)
    {
        var query = dbContext.Reservations
            .Include(r => r.Member)
            .Include(r => r.Book)
            .AsQueryable();

        if (filter.MemberId.HasValue)
        {
            query = query.Where(r => r.MemberId == filter.MemberId.Value);
        }

        if (filter.BookId.HasValue)
        {
            query = query.Where(r => r.BookId == filter.BookId.Value);
        }

        if (filter.Status.HasValue)
        {
            query = query.Where(r => r.Status == filter.Status.Value);
        }

        var totalCount = await query.CountAsync(cancellationToken);
        var items = await query
            .OrderByDescending(r => r.ReservedAtUtc)
            .ThenBy(r => r.QueueTicket)
            .ThenBy(r => r.Id)
            .Skip(skip)
            .Take(take)
            .ToListAsync(cancellationToken);

        return new PagedList<Reservation>(items, totalCount);
    }

    public Task<int> CountLowerPendingTicketsAsync(
        Guid bookId,
        long queueTicket,
        CancellationToken cancellationToken = default) =>
        dbContext.Reservations.CountAsync(
            r => r.BookId == bookId
                 && r.Status == ReservationStatus.Pending
                 && r.QueueTicket < queueTicket,
            cancellationToken);

    public Task<bool> HasReservationsForBookAsync(Guid bookId, CancellationToken cancellationToken = default) =>
        dbContext.Reservations.AnyAsync(r => r.BookId == bookId, cancellationToken);

    public Task<bool> HasReservationsForBookCopyAsync(Guid bookCopyId, CancellationToken cancellationToken = default) =>
        dbContext.Reservations.AnyAsync(
            r => r.BookCopyId == bookCopyId || r.AssignedBookCopyId == bookCopyId,
            cancellationToken);

    public async Task<IReadOnlyList<Reservation>> GetPendingQueueForBookAsync(
        Guid bookId,
        CancellationToken cancellationToken = default) =>
        await dbContext.Reservations
            .Include(r => r.Member)
            .Where(r => r.BookId == bookId && r.Status == ReservationStatus.Pending)
            .OrderBy(r => r.QueueTicket)
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<Guid>> GetLendableCopyIdsForBookAsync(
        Guid bookId,
        CancellationToken cancellationToken = default) =>
        await dbContext.BookCopies
            .Where(c => c.BookId == bookId
                        && !dbContext.Loans.Any(l => l.BookCopyId == c.Id && l.ReturnedAtUtc == null)
                        && !dbContext.Reservations.Any(
                            r => r.BookCopyId == c.Id && r.Status == ReservationStatus.ReadyForPickup))
            .OrderBy(c => c.Barcode)
            .ThenBy(c => c.Id)
            .Select(c => c.Id)
            .ToListAsync(cancellationToken);

    public async Task PromoteToReadyForPickupAsync(
        Guid reservationId,
        Guid bookCopyId,
        DateTime readyAtUtc,
        CancellationToken cancellationToken = default)
    {
        var reservation = await GetRequiredAsync(reservationId, cancellationToken);
        ApplyReadyPromotion(reservation, bookCopyId, readyAtUtc);
        await dbContext.SaveChangesWithConflictTranslationAsync(cancellationToken);
    }

    public async Task PromoteInCurrentTransactionAsync(
        Reservation reservation,
        Guid bookCopyId,
        DateTime readyAtUtc,
        CancellationToken cancellationToken = default)
    {
        EnsureActiveHostTransaction();
        ApplyReadyPromotion(reservation, bookCopyId, readyAtUtc);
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
        ApplyCancellation(reservation, cancelledBy, cancelledByUserId, cancellationReason, cancelledAtUtc);
        await dbContext.SaveChangesWithConflictTranslationAsync(cancellationToken);
    }

    public async Task<Reservation> CancelInCurrentTransactionAsync(
        Guid reservationId,
        string cancelledBy,
        Guid? cancelledByUserId,
        string? cancellationReason,
        DateTime cancelledAtUtc,
        CancellationToken cancellationToken = default)
    {
        EnsureActiveHostTransaction();
        var reservation = await GetRequiredAsync(reservationId, cancellationToken);
        ApplyCancellation(reservation, cancelledBy, cancelledByUserId, cancellationReason, cancelledAtUtc);
        await dbContext.SaveChangesWithConflictTranslationAsync(cancellationToken);
        return reservation;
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

        ApplyExpiration(reservation, expiredByUserId, expiredAtUtc);
        await dbContext.SaveChangesWithConflictTranslationAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<(Guid BookId, Guid BookCopyId)>> ExpireOverdueInCurrentTransactionAsync(
        Guid? expiredByUserId,
        DateTime expiredAtUtc,
        CancellationToken cancellationToken = default)
    {
        EnsureActiveHostTransaction();

        var overdue = await dbContext.Reservations
            .Where(r => r.Status == ReservationStatus.ReadyForPickup
                        && r.PickupDeadlineUtc != null
                        && r.PickupDeadlineUtc < expiredAtUtc)
            .OrderBy(r => r.BookId)
            .ThenBy(r => r.QueueTicket)
            .ToListAsync(cancellationToken);

        var released = new List<(Guid BookId, Guid BookCopyId)>();
        foreach (var reservation in overdue)
        {
            if (reservation.BookCopyId.HasValue)
            {
                released.Add((reservation.BookId, reservation.BookCopyId.Value));
            }

            ApplyExpiration(reservation, expiredByUserId, expiredAtUtc);
        }

        if (overdue.Count > 0)
        {
            await dbContext.SaveChangesWithConflictTranslationAsync(cancellationToken);
        }

        return released;
    }

    public Task CancelAllActiveForMemberAsync(
        Guid memberId,
        DateTime cancelledAtUtc,
        CancellationToken cancellationToken = default) =>
        transactionCoordinator.ExecuteInTransactionAsync(
            ct => CancelAllActiveInCurrentTransactionAsync(memberId, cancelledAtUtc, ct),
            useWriteLockIsolation: true,
            cancellationToken: cancellationToken);

    public async Task<IReadOnlyList<(Guid BookId, Guid BookCopyId)>> CancelAllActiveInCurrentTransactionAsync(
        Guid memberId,
        DateTime cancelledAtUtc,
        CancellationToken cancellationToken = default)
    {
        EnsureActiveHostTransaction();

        var active = await dbContext.Reservations
            .Where(r => r.MemberId == memberId
                        && (r.Status == ReservationStatus.Pending
                            || r.Status == ReservationStatus.ReadyForPickup))
            .OrderBy(r => r.BookId)
            .ThenBy(r => r.QueueTicket)
            .ToListAsync(cancellationToken);

        var released = new List<(Guid BookId, Guid BookCopyId)>();
        foreach (var reservation in active)
        {
            if (reservation.Status == ReservationStatus.ReadyForPickup && reservation.BookCopyId.HasValue)
            {
                released.Add((reservation.BookId, reservation.BookCopyId.Value));
            }

            ApplyCancellation(
                reservation,
                ReservationTransitionValidator.SystemActor,
                null,
                "MemberDeactivated",
                cancelledAtUtc);
        }

        if (active.Count > 0)
        {
            await dbContext.SaveChangesWithConflictTranslationAsync(cancellationToken);
        }

        return released;
    }

    public async Task RemoveCounterIfExistsAsync(Guid bookId, CancellationToken cancellationToken = default)
    {
        EnsureActiveHostTransaction();
        var counter = await dbContext.BookReservationCounters
            .FirstOrDefaultAsync(c => c.BookId == bookId, cancellationToken);
        if (counter is not null)
        {
            dbContext.BookReservationCounters.Remove(counter);
            await dbContext.SaveChangesWithConflictTranslationAsync(cancellationToken);
        }
    }

    private void ApplyReadyPromotion(Reservation reservation, Guid bookCopyId, DateTime readyAtUtc)
    {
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
    }

    private void ApplyCancellation(
        Reservation reservation,
        string cancelledBy,
        Guid? cancelledByUserId,
        string? cancellationReason,
        DateTime cancelledAtUtc)
    {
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
    }

    private void ApplyExpiration(
        Reservation reservation,
        Guid? expiredByUserId,
        DateTime expiredAtUtc)
    {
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
    }

    private void EnsureActiveHostTransaction()
    {
        if (!transactionCoordinator.HasActiveTransaction)
        {
            throw new InvalidOperationException(
                "Participate-mode repository operations require an active host transaction.");
        }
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
}
