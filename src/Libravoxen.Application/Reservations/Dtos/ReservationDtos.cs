using Libravoxen.Domain.Reservations;

namespace Libravoxen.Application.Reservations.Dtos;

public record ReservationDto(
    Guid Id,
    Guid MemberId,
    string MemberNumber,
    string MemberFullName,
    Guid BookId,
    string BookTitle,
    Guid? BookCopyId,
    Guid? AssignedBookCopyId,
    ReservationStatus Status,
    long QueueTicket,
    int? QueuePosition,
    DateTime ReservedAtUtc,
    DateTime? ReadyAtUtc,
    DateTime? PickupDeadlineUtc,
    DateTime? CompletedAtUtc,
    DateTime? CancelledAtUtc,
    DateTime? ExpiredAtUtc,
    string? CancelledBy,
    Guid? CancelledByUserId,
    string? CancellationReason,
    Guid CreatedByUserId,
    DateTime CreatedAtUtc,
    Guid? ExpiredByUserId);

public record CreateStaffReservationRequest(Guid MemberId, Guid BookId);

public record CancelReservationRequest(string CancellationReason);

public record ReservationListFilter(
    Guid? MemberId = null,
    Guid? BookId = null,
    ReservationStatus? Status = null);

public record ExpirySweepResultDto(
    int ExpiredCount,
    int PromotedCount,
    DateTime ProcessedAtUtc);
