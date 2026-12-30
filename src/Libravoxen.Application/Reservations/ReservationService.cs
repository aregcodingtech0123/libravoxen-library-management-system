using Libravoxen.Application.Books;
using Libravoxen.Application.Common.Exceptions;
using Libravoxen.Application.Common.Pagination;
using Libravoxen.Application.Common.Transactions;
using Libravoxen.Application.Members;
using Libravoxen.Application.Reservations.Dtos;
using Libravoxen.Domain.Entities;
using Libravoxen.Domain.Reservations;

namespace Libravoxen.Application.Reservations;

public sealed class ReservationService(
    IReservationRepository reservationRepository,
    IReservationAllocationService allocationService,
    IMemberRepository memberRepository,
    IBookRepository bookRepository,
    ILibravoxenTransactionCoordinator transactionCoordinator,
    IReservationCreateGate createGate,
    TimeProvider timeProvider) : IReservationService
{
    public Task<ReservationDto> CreateAsync(
        CreateStaffReservationRequest request,
        Guid staffUserId,
        CancellationToken cancellationToken = default)
    {
        EnsureStaffUserId(staffUserId);
        if (request.MemberId == Guid.Empty || request.BookId == Guid.Empty)
        {
            throw new ValidationException("MemberId and BookId are required.");
        }

        return transactionCoordinator.ExecuteWithTransientRetryAsync(
            ct => CreateInHostTransactionAsync(request, staffUserId, ct),
            beforeAttempt: createGate.WaitBeforeMemberLockAsync,
            useWriteLockIsolation: true,
            cancellationToken: cancellationToken);
    }

    public async Task<ReservationDto> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var reservation = await reservationRepository.GetByIdAsync(id, cancellationToken)
            ?? throw new NotFoundException($"Reservation '{id}' was not found.");

        return await MapToDtoAsync(reservation, cancellationToken);
    }

    public async Task<PagedResult<ReservationDto>> ListAsync(
        ReservationListFilter filter,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        var skip = PaginationValidator.CalculateSkip(page, pageSize);
        var pageResult = await reservationRepository.ListAsync(filter, skip, pageSize, cancellationToken);
        var items = new List<ReservationDto>(pageResult.Items.Count);
        foreach (var reservation in pageResult.Items)
        {
            items.Add(await MapToDtoAsync(reservation, cancellationToken));
        }

        return PaginationValidator.Create(items, page, pageSize, pageResult.TotalCount);
    }

    public Task<ReservationDto> CancelAsync(
        Guid reservationId,
        CancelReservationRequest request,
        Guid staffUserId,
        CancellationToken cancellationToken = default)
    {
        EnsureStaffUserId(staffUserId);
        if (string.IsNullOrWhiteSpace(request.CancellationReason))
        {
            throw new ValidationException(ReservationMessages.CancellationReasonRequired);
        }

        return transactionCoordinator.ExecuteWithTransientRetryAsync(
            ct => CancelInHostTransactionAsync(reservationId, request.CancellationReason.Trim(), staffUserId, ct),
            useWriteLockIsolation: true,
            cancellationToken: cancellationToken);
    }

    public Task<ExpirySweepResultDto> ExpireOverdueAsync(
        Guid staffUserId,
        CancellationToken cancellationToken = default)
    {
        EnsureStaffUserId(staffUserId);
        return transactionCoordinator.ExecuteWithTransientRetryAsync(
            ct => ExpireInHostTransactionAsync(staffUserId, ct),
            useWriteLockIsolation: true,
            cancellationToken: cancellationToken);
    }

    private async Task<ReservationDto> CreateInHostTransactionAsync(
        CreateStaffReservationRequest request,
        Guid staffUserId,
        CancellationToken cancellationToken)
    {
        var member = await memberRepository.GetByIdAsync(request.MemberId, cancellationToken)
            ?? throw new NotFoundException($"Member '{request.MemberId}' was not found.");
        if (!member.IsActive)
        {
            throw new ConflictException(ReservationMessages.InactiveMember);
        }

        var book = await bookRepository.GetByIdAsync(request.BookId, cancellationToken)
            ?? throw new NotFoundException($"Book '{request.BookId}' was not found.");
        if (book.Copies.Count == 0)
        {
            throw new ConflictException(ReservationMessages.ZeroCopyBook);
        }

        var created = await reservationRepository.CreatePendingInCurrentTransactionAsync(
            request.MemberId,
            request.BookId,
            staffUserId,
            cancellationToken);

        var utcNow = timeProvider.GetUtcNow().UtcDateTime;
        await allocationService.TryPromoteAvailableCopiesAsync(
            request.BookId,
            utcNow,
            cancellationToken: cancellationToken);

        var persisted = await reservationRepository.GetByIdAsync(created.Id, cancellationToken) ?? created;
        return await MapToDtoAsync(persisted, cancellationToken);
    }

    private async Task<ReservationDto> CancelInHostTransactionAsync(
        Guid reservationId,
        string cancellationReason,
        Guid staffUserId,
        CancellationToken cancellationToken)
    {
        var reservation = await reservationRepository.GetByIdAsync(reservationId, cancellationToken)
            ?? throw new NotFoundException($"Reservation '{reservationId}' was not found.");

        if (reservation.Status == ReservationStatus.Cancelled)
        {
            return await MapToDtoAsync(reservation, cancellationToken);
        }

        if (reservation.Status is ReservationStatus.Completed or ReservationStatus.Expired)
        {
            throw new ConflictException(ReservationMessages.CannotCancelTerminalReservation);
        }

        var wasReady = reservation.Status == ReservationStatus.ReadyForPickup;
        var releasedCopyId = reservation.BookCopyId;
        var bookId = reservation.BookId;
        var utcNow = timeProvider.GetUtcNow().UtcDateTime;

        var cancelled = await reservationRepository.CancelInCurrentTransactionAsync(
            reservationId,
            ReservationTransitionValidator.StaffActor,
            staffUserId,
            cancellationReason,
            utcNow,
            cancellationToken);

        if (wasReady && releasedCopyId.HasValue)
        {
            await allocationService.TryPromoteAvailableCopiesAsync(
                bookId,
                utcNow,
                preferredCopyIds: [releasedCopyId.Value],
                cancellationToken: cancellationToken);
        }

        var persisted = await reservationRepository.GetByIdAsync(cancelled.Id, cancellationToken) ?? cancelled;
        return await MapToDtoAsync(persisted, cancellationToken);
    }

    private async Task<ExpirySweepResultDto> ExpireInHostTransactionAsync(
        Guid staffUserId,
        CancellationToken cancellationToken)
    {
        var utcNow = timeProvider.GetUtcNow().UtcDateTime;
        var released = await reservationRepository.ExpireOverdueInCurrentTransactionAsync(
            staffUserId,
            utcNow,
            cancellationToken);

        var promotedCount = 0;
        foreach (var bookGroup in released.GroupBy(item => item.BookId))
        {
            var preferred = bookGroup.Select(item => item.BookCopyId).Distinct().ToArray();
            promotedCount += await allocationService.TryPromoteAvailableCopiesAsync(
                bookGroup.Key,
                utcNow,
                preferredCopyIds: preferred,
                cancellationToken: cancellationToken);
        }

        return new ExpirySweepResultDto(released.Count, promotedCount, utcNow);
    }

    private async Task<ReservationDto> MapToDtoAsync(Reservation reservation, CancellationToken cancellationToken)
    {
        int? queuePosition = null;
        if (reservation.Status == ReservationStatus.Pending)
        {
            var lower = await reservationRepository.CountLowerPendingTicketsAsync(
                reservation.BookId,
                reservation.QueueTicket,
                cancellationToken);
            queuePosition = lower + 1;
        }

        return new ReservationDto(
            reservation.Id,
            reservation.MemberId,
            reservation.Member?.MemberNumber ?? string.Empty,
            reservation.Member is null
                ? string.Empty
                : $"{reservation.Member.FirstName} {reservation.Member.LastName}",
            reservation.BookId,
            reservation.Book?.Title ?? string.Empty,
            reservation.BookCopyId,
            reservation.AssignedBookCopyId,
            reservation.Status,
            reservation.QueueTicket,
            queuePosition,
            reservation.ReservedAtUtc,
            reservation.ReadyAtUtc,
            reservation.PickupDeadlineUtc,
            reservation.CompletedAtUtc,
            reservation.CancelledAtUtc,
            reservation.ExpiredAtUtc,
            reservation.CancelledBy,
            reservation.CancelledByUserId,
            reservation.CancellationReason,
            reservation.CreatedByUserId,
            reservation.CreatedAtUtc,
            reservation.ExpiredByUserId);
    }

    private static void EnsureStaffUserId(Guid staffUserId)
    {
        if (staffUserId == Guid.Empty)
        {
            throw new ValidationException(ReservationMessages.StaffUserIdRequired);
        }
    }
}
