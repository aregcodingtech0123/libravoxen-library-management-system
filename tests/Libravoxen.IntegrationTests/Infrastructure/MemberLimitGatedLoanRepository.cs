using Libravoxen.Application.Common.Pagination;
using Libravoxen.Application.Loans;
using Libravoxen.Domain.Entities;

namespace Libravoxen.IntegrationTests.Infrastructure;

/// <summary>
/// Test-only decorator that synchronizes member active-loan count checks during concurrent checkout tests.
/// </summary>
public sealed class MemberLimitGatedLoanRepository(
    ILoanRepository inner,
    MemberActiveLoanCountGate gate) : ILoanRepository
{
    public Task<bool> HasLoansForBookAsync(Guid bookId, CancellationToken cancellationToken = default) =>
        inner.HasLoansForBookAsync(bookId, cancellationToken);

    public Task<bool> HasLoansForBookCopyAsync(Guid bookCopyId, CancellationToken cancellationToken = default) =>
        inner.HasLoansForBookCopyAsync(bookCopyId, cancellationToken);

    public Task<bool> HasActiveLoanForBookCopyAsync(Guid bookCopyId, CancellationToken cancellationToken = default) =>
        inner.HasActiveLoanForBookCopyAsync(bookCopyId, cancellationToken);

    public async Task<int> CountActiveLoansForMemberAsync(
        Guid memberId,
        CancellationToken cancellationToken = default)
    {
        var count = await inner.CountActiveLoansForMemberAsync(memberId, cancellationToken);
        await gate.WaitAfterActiveLoanCountObservedAsync(count, cancellationToken);
        return count;
    }

    public Task<PagedList<Loan>> ListAsync(
        LoanListFilter filter,
        int skip,
        int take,
        CancellationToken cancellationToken = default) =>
        inner.ListAsync(filter, skip, take, cancellationToken);

    public Task<Loan?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        inner.GetByIdAsync(id, cancellationToken);

    public Task AddAsync(Loan loan, CancellationToken cancellationToken = default) =>
        inner.AddAsync(loan, cancellationToken);

    public void Update(Loan loan) => inner.Update(loan);

    public Task SaveChangesAsync(CancellationToken cancellationToken = default) =>
        inner.SaveChangesAsync(cancellationToken);
}