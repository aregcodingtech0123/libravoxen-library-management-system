namespace Libravoxen.Application.Loans;

public record LoanListFilter(
    Guid? MemberId = null,
    Guid? BookCopyId = null,
    bool? ActiveOnly = null,
    bool? OverdueOnly = null,
    DateTime? OverdueAsOfUtc = null);