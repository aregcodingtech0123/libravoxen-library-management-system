using Libravoxen.Application.Common.Pagination;
using Libravoxen.Application.Loans;
using Libravoxen.Domain.Entities;

namespace Libravoxen.IntegrationTests.Infrastructure;

/// <summary>
/// Test-only decorator that synchronizes two checkout flows after a successful availability pre-check.
/// </summary>
public sealed class GatedLoanRepository(ILoanRepository inner, CheckoutConcurrencyGate gate) : ILoanRepository
{
    public Task<bool> HasLoansForBookAsync(Guid bookId, CancellationToken cancellationToken = default) =>
        inner.HasLoansForBookAsync(bookId, cancellationToken);

    public Task<bool> HasLoansForBookCopyAsync(Guid bookCopyId, CancellationToken cancellationToken = default) =>
        inner.HasLoansForBookCopyAsync(bookCopyId, cancellationToken);

    public async Task<bool> HasActiveLoanForBookCopyAsync(
        Guid bookCopyId,
        CancellationToken cancellationToken = default)
    {
        var hasActiveLoan = await inner.HasActiveLoanForBookCopyAsync(bookCopyId, cancellationToken);
        if (!hasActiveLoan)
        {
            await gate.WaitAfterAvailabilityPreCheckAsync(cancellationToken);
        }

        return hasActiveLoan;
    }

    public Task<int> CountActiveLoansForMemberAsync(Guid memberId, CancellationToken cancellationToken = default) =>
        inner.CountActiveLoansForMemberAsync(memberId, cancellationToken);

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