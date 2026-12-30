using Libravoxen.Application.Common.Exceptions;
using Libravoxen.Application.Reservations;
using Libravoxen.Domain.Entities;
using Libravoxen.Domain.Reservations;

namespace Libravoxen.UnitTests.Reservations;

public class ReservationTransitionValidatorTests
{
    [Fact]
    public void ValidateCreate_RequiresCreatedByUserIdAndPending()
    {
        var reservation = Pending();
        reservation.CreatedByUserId = Guid.Empty;

        Assert.Throws<ValidationException>(() => ReservationTransitionValidator.ValidateCreate(reservation));
    }

    [Fact]
    public void ValidateCreate_AcceptsPendingWithRequiredFields()
    {
        ReservationTransitionValidator.ValidateCreate(Pending());
    }

    [Theory]
    [InlineData(ReservationStatus.Pending, ReservationStatus.ReadyForPickup)]
    [InlineData(ReservationStatus.Pending, ReservationStatus.Cancelled)]
    [InlineData(ReservationStatus.ReadyForPickup, ReservationStatus.Completed)]
    [InlineData(ReservationStatus.ReadyForPickup, ReservationStatus.Cancelled)]
    [InlineData(ReservationStatus.ReadyForPickup, ReservationStatus.Expired)]
    public void CanTransition_AllowsApprovedPairs(ReservationStatus from, ReservationStatus to)
    {
        Assert.True(ReservationStatusRules.CanTransition(from, to));
    }

    [Theory]
    [InlineData(ReservationStatus.Pending, ReservationStatus.Completed)]
    [InlineData(ReservationStatus.Completed, ReservationStatus.Pending)]
    [InlineData(ReservationStatus.ReadyForPickup, ReservationStatus.Pending)]
    [InlineData(ReservationStatus.Cancelled, ReservationStatus.Pending)]
    public void CanTransition_RejectsInvalidPairs(ReservationStatus from, ReservationStatus to)
    {
        Assert.False(ReservationStatusRules.CanTransition(from, to));
    }

    [Fact]
    public void ValidateTransition_ReadyForPickupRequiresCopyAndDeadline()
    {
        var reservation = Pending();
        reservation.Status = ReservationStatus.ReadyForPickup;

        Assert.Throws<ValidationException>(() =>
            ReservationTransitionValidator.ValidateTransition(
                reservation,
                ReservationStatus.Pending,
                ReservationStatus.ReadyForPickup,
                assignedBookCopyIdBefore: null));
    }

    [Fact]
    public void ValidateStatusColumns_CancelledClearsOperationalCopyButAllowsAssignedHistory()
    {
        var copyId = Guid.NewGuid();
        var reservation = Pending();
        reservation.Status = ReservationStatus.Cancelled;
        reservation.CancelledAtUtc = DateTime.UtcNow;
        reservation.CancelledBy = ReservationTransitionValidator.StaffActor;
        reservation.CancelledByUserId = Guid.NewGuid();
        reservation.AssignedBookCopyId = copyId;
        reservation.BookCopyId = null;

        ReservationTransitionValidator.ValidateStatusColumns(reservation);
    }

    [Fact]
    public void ValidateStatusColumns_RejectsClearingAssignedCopyAfterReadyWhenTransitioningToCancel()
    {
        var reservation = Ready();
        var assignedBefore = reservation.AssignedBookCopyId;
        reservation.Status = ReservationStatus.Cancelled;
        reservation.BookCopyId = null;
        reservation.CancelledAtUtc = DateTime.UtcNow;
        reservation.CancelledBy = ReservationTransitionValidator.MemberActor;
        reservation.CancelledByUserId = Guid.NewGuid();
        reservation.AssignedBookCopyId = null;

        Assert.Throws<ValidationException>(() =>
            ReservationTransitionValidator.ValidateTransition(
                reservation,
                ReservationStatus.ReadyForPickup,
                ReservationStatus.Cancelled,
                assignedBookCopyIdBefore: assignedBefore));
    }

    [Fact]
    public void ValidateTransition_ReadyForPickup_AcceptsInitialAssignment()
    {
        var copyId = Guid.NewGuid();
        var readyAt = DateTime.UtcNow;
        var reservation = Pending();
        reservation.Status = ReservationStatus.ReadyForPickup;
        reservation.BookCopyId = copyId;
        reservation.AssignedBookCopyId = copyId;
        reservation.ReadyAtUtc = readyAt;
        reservation.PickupDeadlineUtc = PickupDeadlineCalculator.FromReadyAtUtc(readyAt);

        ReservationTransitionValidator.ValidateTransition(
            reservation,
            ReservationStatus.Pending,
            ReservationStatus.ReadyForPickup,
            assignedBookCopyIdBefore: null);
    }

    [Fact]
    public void ValidateTransition_RejectsReassigningAssignedBookCopyId()
    {
        var reservation = Ready();
        var originalAssigned = reservation.AssignedBookCopyId!.Value;
        reservation.AssignedBookCopyId = Guid.NewGuid();
        reservation.BookCopyId = reservation.AssignedBookCopyId;
        reservation.Status = ReservationStatus.Cancelled;
        reservation.BookCopyId = null;
        reservation.CancelledAtUtc = DateTime.UtcNow;
        reservation.CancelledBy = ReservationTransitionValidator.StaffActor;
        reservation.CancelledByUserId = Guid.NewGuid();

        Assert.Throws<ValidationException>(() =>
            ReservationTransitionValidator.ValidateTransition(
                reservation,
                ReservationStatus.ReadyForPickup,
                ReservationStatus.Cancelled,
                assignedBookCopyIdBefore: originalAssigned));
    }

    [Fact]
    public void ValidateTransition_TerminalCancel_PreservesHistoricalAssignment()
    {
        var reservation = Ready();
        var assignedBefore = reservation.AssignedBookCopyId;
        reservation.Status = ReservationStatus.Cancelled;
        reservation.BookCopyId = null;
        reservation.CancelledAtUtc = DateTime.UtcNow;
        reservation.CancelledBy = ReservationTransitionValidator.MemberActor;
        reservation.CancelledByUserId = Guid.NewGuid();

        ReservationTransitionValidator.ValidateTransition(
            reservation,
            ReservationStatus.ReadyForPickup,
            ReservationStatus.Cancelled,
            assignedBookCopyIdBefore: assignedBefore);

        Assert.Equal(assignedBefore, reservation.AssignedBookCopyId);
    }

    [Fact]
    public void ValidateTransition_TerminalExpire_PreservesHistoricalAssignment()
    {
        var reservation = Ready();
        var assignedBefore = reservation.AssignedBookCopyId;
        reservation.Status = ReservationStatus.Expired;
        reservation.BookCopyId = null;
        reservation.ExpiredAtUtc = DateTime.UtcNow;

        ReservationTransitionValidator.ValidateTransition(
            reservation,
            ReservationStatus.ReadyForPickup,
            ReservationStatus.Expired,
            assignedBookCopyIdBefore: assignedBefore);

        Assert.Equal(assignedBefore, reservation.AssignedBookCopyId);
    }

    [Fact]
    public void ValidateTransition_TerminalCompleted_PreservesHistoricalAssignment()
    {
        var reservation = Ready();
        var assignedBefore = reservation.AssignedBookCopyId;
        reservation.Status = ReservationStatus.Completed;
        reservation.FulfilledLoanId = Guid.NewGuid();
        reservation.CompletedAtUtc = DateTime.UtcNow;

        ReservationTransitionValidator.ValidateTransition(
            reservation,
            ReservationStatus.ReadyForPickup,
            ReservationStatus.Completed,
            assignedBookCopyIdBefore: assignedBefore);

        Assert.Equal(assignedBefore, reservation.AssignedBookCopyId);
    }

    private static Reservation Pending() => new()
    {
        Id = Guid.NewGuid(),
        MemberId = Guid.NewGuid(),
        BookId = Guid.NewGuid(),
        Status = ReservationStatus.Pending,
        QueueTicket = 1,
        ReservedAtUtc = DateTime.UtcNow,
        CreatedAtUtc = DateTime.UtcNow,
        CreatedByUserId = Guid.NewGuid()
    };

    private static Reservation Ready()
    {
        var copyId = Guid.NewGuid();
        var readyAt = DateTime.UtcNow;
        return new Reservation
        {
            Id = Guid.NewGuid(),
            MemberId = Guid.NewGuid(),
            BookId = Guid.NewGuid(),
            Status = ReservationStatus.ReadyForPickup,
            QueueTicket = 1,
            ReservedAtUtc = readyAt,
            CreatedAtUtc = readyAt,
            CreatedByUserId = Guid.NewGuid(),
            BookCopyId = copyId,
            AssignedBookCopyId = copyId,
            ReadyAtUtc = readyAt,
            PickupDeadlineUtc = PickupDeadlineCalculator.FromReadyAtUtc(readyAt)
        };
    }
}
