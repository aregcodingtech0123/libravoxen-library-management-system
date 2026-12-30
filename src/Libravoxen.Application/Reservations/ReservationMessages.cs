namespace Libravoxen.Application.Reservations;

public static class ReservationMessages
{
    public const string MaxActiveReservationsPerMember =
        "This member has reached the maximum of 3 active reservations.";

    public const string DuplicateActiveReservationForTitle =
        "This member already has an active reservation for this title.";

    public const string DuplicateQueueTicket =
        "A reservation with this queue ticket already exists for the title.";

    public const string DuplicateReadyHoldForCopy =
        "This copy is already held for pickup.";

    public const string DuplicateFulfilledLoan =
        "This loan already fulfills a reservation.";

    public const string ZeroCopyBook =
        "Reservations cannot be created for a title with no physical copies.";

    public const string InactiveMember =
        "Cannot create a reservation for an inactive member.";

    public const string CannotCancelTerminalReservation =
        "Completed or expired reservations cannot be cancelled.";

    public const string CancellationReasonRequired =
        "CancellationReason is required.";

    public const string StaffUserIdRequired =
        "Staff user identity is required.";

    public const string BookHasReservationHistory =
        "Cannot delete a book that has reservation history. Historical reservations must be preserved.";

    public const string BookCopyHasReservationHistory =
        "Cannot delete a book copy that is referenced by reservation history.";
}
