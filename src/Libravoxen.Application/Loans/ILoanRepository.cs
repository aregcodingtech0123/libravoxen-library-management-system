using Libravoxen.Application.Common.Pagination;
using Libravoxen.Domain.Entities;

namespace Libravoxen.Application.Loans;

public interface ILoanRepository
{
    Task<bool> HasLoansForBookAsync(Guid bookId, CancellationToken cancellationToken = default);

    Task<bool> HasLoansForBookCopyAsync(Guid bookCopyId, CancellationToken cancellationToken = default);

    Task<bool> HasActiveLoanForBookCopyAsync(Guid bookCopyId, CancellationToken cancellationToken = default);

    Task<int> CountActiveLoansForMemberAsync(Guid memberId, CancellationToken cancellationToken = default);

    Task<PagedList<Loan>> ListAsync(
        LoanListFilter filter,
        int skip,
        int take,
        CancellationToken cancellationToken = default);

    Task<Loan?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);

    Task AddAsync(Loan loan, CancellationToken cancellationToken = default);

    void Update(Loan loan);

    Task SaveChangesAsync(CancellationToken cancellationToken = default);
}