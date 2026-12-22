namespace Libravoxen.Application.Loans.Dtos;

public record LoanDto(
    Guid Id,
    Guid MemberId,
    Guid BookCopyId,
    string Barcode,
    string BookTitle,
    DateTime CheckedOutAtUtc,
    DateTime DueAtUtc,
    DateTime? ReturnedAtUtc,
    bool IsActive,
    bool IsOverdue);