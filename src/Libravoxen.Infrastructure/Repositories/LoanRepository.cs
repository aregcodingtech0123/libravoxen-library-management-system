using Libravoxen.Application.Common.Pagination;
using Libravoxen.Application.Loans;
using Libravoxen.Domain.Entities;
using Libravoxen.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Libravoxen.Infrastructure.Repositories;

public class LoanRepository(LibravoxenDbContext dbContext) : ILoanRepository
{
    public Task<bool> HasLoansForBookAsync(Guid bookId, CancellationToken cancellationToken = default) =>
        dbContext.Loans.AnyAsync(
            l => l.BookCopy.BookId == bookId,
            cancellationToken);

    public Task<bool> HasLoansForBookCopyAsync(Guid bookCopyId, CancellationToken cancellationToken = default) =>
        dbContext.Loans.AnyAsync(l => l.BookCopyId == bookCopyId, cancellationToken);

    public Task<bool> HasActiveLoanForBookCopyAsync(Guid bookCopyId, CancellationToken cancellationToken = default) =>
        dbContext.Loans.AnyAsync(
            l => l.BookCopyId == bookCopyId && l.ReturnedAtUtc == null,
            cancellationToken);

    public Task<int> CountActiveLoansForMemberAsync(Guid memberId, CancellationToken cancellationToken = default) =>
        dbContext.Loans.CountAsync(
            l => l.MemberId == memberId && l.ReturnedAtUtc == null,
            cancellationToken);

    public async Task<PagedList<Loan>> ListAsync(
        LoanListFilter filter,
        int skip,
        int take,
        CancellationToken cancellationToken = default)
    {
        var query = BuildLoanQueryWithDetails();

        if (filter.MemberId is Guid memberId)
        {
            query = query.Where(l => l.MemberId == memberId);
        }

        if (filter.BookCopyId is Guid bookCopyId)
        {
            query = query.Where(l => l.BookCopyId == bookCopyId);
        }

        if (filter.ActiveOnly is true)
        {
            query = query.Where(l => l.ReturnedAtUtc == null);
        }
        else if (filter.ActiveOnly is false)
        {
            query = query.Where(l => l.ReturnedAtUtc != null);
        }

        if (filter.OverdueOnly is true)
        {
            var asOfUtc = filter.OverdueAsOfUtc
                ?? throw new InvalidOperationException(
                    "OverdueAsOfUtc must be set when OverdueOnly is true.");

            query = query.Where(l => l.ReturnedAtUtc == null && l.DueAtUtc < asOfUtc);
        }

        var totalCount = await query.CountAsync(cancellationToken);
        var items = await query
            .OrderByDescending(l => l.CheckedOutAtUtc)
            .ThenByDescending(l => l.Id)
            .Skip(skip)
            .Take(take)
            .ToListAsync(cancellationToken);

        return new PagedList<Loan>(items, totalCount);
    }

    public Task<Loan?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        BuildLoanQueryWithDetails()
            .FirstOrDefaultAsync(l => l.Id == id, cancellationToken);

    public Task AddAsync(Loan loan, CancellationToken cancellationToken = default) =>
        dbContext.Loans.AddAsync(loan, cancellationToken).AsTask();

    /// <summary>
    /// Persists changes to a <see cref="Loan"/>. When the entity is already tracked by this
    /// scoped <see cref="LibravoxenDbContext"/> (typical after <see cref="GetByIdAsync"/>),
    /// scalar changes are detected automatically; this avoids <c>DbSet.Update</c> on the graph.
    /// </summary>
    public void Update(Loan loan)
    {
        var entry = dbContext.Entry(loan);
        if (entry.State == EntityState.Detached)
        {
            dbContext.Loans.Attach(loan);
            entry.Property(l => l.ReturnedAtUtc).IsModified = true;
        }
    }

    public Task SaveChangesAsync(CancellationToken cancellationToken = default) =>
        dbContext.SaveChangesWithConflictTranslationAsync(cancellationToken);

    private IQueryable<Loan> BuildLoanQueryWithDetails() =>
        dbContext.Loans
            .Include(l => l.BookCopy)
            .ThenInclude(c => c.Book);
}