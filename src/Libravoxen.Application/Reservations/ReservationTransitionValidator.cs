using Libravoxen.Application.Common.Exceptions;
using Libravoxen.Domain.Entities;
using Libravoxen.Domain.Reservations;

namespace Libravoxen.Application.Reservations;

public static class ReservationTransitionValidator
{
    public const string MemberActor = "Member";
    public const string StaffActor = "Staff";
    public const string SystemActor = "System";

    public static void ValidateCreate(Reservation reservation)
    {
        if (reservation.CreatedByUserId == Guid.Empty)
        {
            throw new ValidationException("CreatedByUserId is required.");
        }

        if (reservation.Status != ReservationStatus.Pending)
        {
            throw new ValidationException("Reservations must be created as Pending.");
        }

        ValidateStatusColumns(reservation);
    }

    public static void ValidateTransition(
        Reservation reservation,
        ReservationStatus from,
        ReservationStatus to,
        Guid? assignedBookCopyIdBefore)
    {
        if (from == to)
        {
            return;
        }

        if (ReservationStatusRules.IsTerminal(from))
        {
            throw new ValidationException("Terminal reservations cannot change status.");
        }

        if (!ReservationStatusRules.CanTransition(from, to))
        {
            throw new ValidationException($"Transition from {from} to {to} is not allowed.");
        }

        ValidateStatusColumns(reservation);
        ValidateAssignedBookCopyImmutability(assignedBookCopyIdBefore, reservation.AssignedBookCopyId);
    }

    public static void ValidateStatusColumns(Reservation reservation)
    {
        switch (reservation.Status)
        {
            case ReservationStatus.Pending:
                RequireNull(reservation.BookCopyId, nameof(reservation.BookCopyId));
                RequireNull(reservation.ReadyAtUtc, nameof(reservation.ReadyAtUtc));
                RequireNull(reservation.PickupDeadlineUtc, nameof(reservation.PickupDeadlineUtc));
                RequireNull(reservation.CompletedAtUtc, nameof(reservation.CompletedAtUtc));
                RequireNull(reservation.CancelledAtUtc, nameof(reservation.CancelledAtUtc));
                RequireNull(reservation.ExpiredAtUtc, nameof(reservation.ExpiredAtUtc));
                RequireNull(reservation.FulfilledLoanId, nameof(reservation.FulfilledLoanId));
                break;
            case ReservationStatus.ReadyForPickup:
                Require(reservation.BookCopyId, nameof(reservation.BookCopyId));
                Require(reservation.AssignedBookCopyId, nameof(reservation.AssignedBookCopyId));
                Require(reservation.ReadyAtUtc, nameof(reservation.ReadyAtUtc));
                Require(reservation.PickupDeadlineUtc, nameof(reservation.PickupDeadlineUtc));
                RequireNull(reservation.CompletedAtUtc, nameof(reservation.CompletedAtUtc));
                RequireNull(reservation.CancelledAtUtc, nameof(reservation.CancelledAtUtc));
                RequireNull(reservation.ExpiredAtUtc, nameof(reservation.ExpiredAtUtc));
                RequireNull(reservation.FulfilledLoanId, nameof(reservation.FulfilledLoanId));
                if (reservation.AssignedBookCopyId != reservation.BookCopyId)
                {
                    throw new ValidationException("AssignedBookCopyId must match BookCopyId while ReadyForPickup.");
                }

                break;
            case ReservationStatus.Completed:
                Require(reservation.BookCopyId, nameof(reservation.BookCopyId));
                Require(reservation.FulfilledLoanId, nameof(reservation.FulfilledLoanId));
                Require(reservation.CompletedAtUtc, nameof(reservation.CompletedAtUtc));
                RequireNull(reservation.CancelledAtUtc, nameof(reservation.CancelledAtUtc));
                RequireNull(reservation.ExpiredAtUtc, nameof(reservation.ExpiredAtUtc));
                break;
            case ReservationStatus.Cancelled:
                Require(reservation.CancelledAtUtc, nameof(reservation.CancelledAtUtc));
                if (string.IsNullOrWhiteSpace(reservation.CancelledBy))
                {
                    throw new ValidationException("CancelledBy is required when Status is Cancelled.");
                }

                RequireNull(reservation.BookCopyId, nameof(reservation.BookCopyId));
                RequireNull(reservation.ExpiredAtUtc, nameof(reservation.ExpiredAtUtc));
                RequireNull(reservation.CompletedAtUtc, nameof(reservation.CompletedAtUtc));
                RequireNull(reservation.FulfilledLoanId, nameof(reservation.FulfilledLoanId));
                ValidateCancelActor(reservation);
                break;
            case ReservationStatus.Expired:
                Require(reservation.ExpiredAtUtc, nameof(reservation.ExpiredAtUtc));
                RequireNull(reservation.BookCopyId, nameof(reservation.BookCopyId));
                RequireNull(reservation.CancelledAtUtc, nameof(reservation.CancelledAtUtc));
                RequireNull(reservation.CompletedAtUtc, nameof(reservation.CompletedAtUtc));
                RequireNull(reservation.FulfilledLoanId, nameof(reservation.FulfilledLoanId));
                break;
            default:
                throw new ValidationException($"Unknown reservation status '{reservation.Status}'.");
        }

        if (reservation.AssignedBookCopyId is not null
            && reservation.Status is ReservationStatus.Pending)
        {
            throw new ValidationException("AssignedBookCopyId must be null while Pending.");
        }
    }

    private static void ValidateAssignedBookCopyImmutability(Guid? assignedBookCopyIdBefore, Guid? assignedBookCopyIdAfter)
    {
        if (assignedBookCopyIdBefore is null)
        {
            return;
        }

        if (assignedBookCopyIdAfter != assignedBookCopyIdBefore)
        {
            throw new ValidationException(
                "AssignedBookCopyId cannot be changed or cleared after it has been set.");
        }
    }

    private static void ValidateCancelActor(Reservation reservation)
    {
        switch (reservation.CancelledBy)
        {
            case MemberActor:
            case StaffActor:
                if (reservation.CancelledByUserId is null)
                {
                    throw new ValidationException("CancelledByUserId is required for Member or Staff cancellation.");
                }

                break;
            case SystemActor:
                if (reservation.CancelledByUserId is not null)
                {
                    throw new ValidationException("CancelledByUserId must be null for System cancellation.");
                }

                break;
            default:
                throw new ValidationException("CancelledBy must be Member, Staff, or System.");
        }
    }

    private static void Require(Guid? value, string name)
    {
        if (value is null)
        {
            throw new ValidationException($"{name} is required.");
        }
    }

    private static void Require(DateTime? value, string name)
    {
        if (value is null)
        {
            throw new ValidationException($"{name} is required.");
        }
    }

    private static void RequireNull(Guid? value, string name)
    {
        if (value is not null)
        {
            throw new ValidationException($"{name} must be null.");
        }
    }

    private static void RequireNull(DateTime? value, string name)
    {
        if (value is not null)
        {
            throw new ValidationException($"{name} must be null.");
        }
    }
}
