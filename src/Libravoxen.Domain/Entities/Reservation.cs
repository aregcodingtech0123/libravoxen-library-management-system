using Libravoxen.Domain.Reservations;

namespace Libravoxen.Domain.Entities;

public class Reservation
{
    public Guid Id { get; set; }

    public Guid MemberId { get; set; }

    public Member Member { get; set; } = null!;

    public Guid BookId { get; set; }

    public Book Book { get; set; } = null!;

    public Guid? BookCopyId { get; set; }

    public BookCopy? BookCopy { get; set; }

    public Guid? AssignedBookCopyId { get; set; }

    public BookCopy? AssignedBookCopy { get; set; }

    public ReservationStatus Status { get; set; }

    public long QueueTicket { get; set; }

    public DateTime ReservedAtUtc { get; set; }

    public DateTime? ReadyAtUtc { get; set; }

    public DateTime? PickupDeadlineUtc { get; set; }

    public DateTime? CompletedAtUtc { get; set; }

    public DateTime? CancelledAtUtc { get; set; }

    public DateTime? ExpiredAtUtc { get; set; }

    public Guid? FulfilledLoanId { get; set; }

    public Loan? FulfilledLoan { get; set; }

    public string? CancelledBy { get; set; }

    public Guid? CancelledByUserId { get; set; }

    public string? CancellationReason { get; set; }

    public Guid CreatedByUserId { get; set; }

    public DateTime CreatedAtUtc { get; set; }

    public Guid? ExpiredByUserId { get; set; }

    public byte[] RowVersion { get; set; } = [];
}
