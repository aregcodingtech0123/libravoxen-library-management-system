using Libravoxen.Application.Books;
using Libravoxen.Application.Common.Pagination;
using Libravoxen.Domain.Entities;
using Libravoxen.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Libravoxen.Infrastructure.Repositories;

public class BookRepository(LibravoxenDbContext dbContext) : IBookRepository
{
    public async Task<PagedList<Book>> ListAsync(
        BookSearchCriteria criteria,
        int skip,
        int take,
        CancellationToken cancellationToken = default)
    {
        var query = dbContext.Books.AsQueryable().ApplySearchCriteria(dbContext, criteria);
        var totalCount = await query.CountAsync(cancellationToken);
        var items = await query
            .Include(b => b.Copies)
            .Include(b => b.Language)
            .Include(b => b.Publisher)
            .Include(b => b.BookAuthors)
            .ThenInclude(ba => ba.Author)
            .Include(b => b.BookCategories)
            .ThenInclude(bc => bc.Category)
            .OrderBy(b => b.Title)
            .ThenBy(b => b.Id)
            .Skip(skip)
            .Take(take)
            .ToListAsync(cancellationToken);

        return new PagedList<Book>(items, totalCount);
    }

    public async Task<Book?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        await dbContext.Books
            .Include(b => b.Copies)
            .Include(b => b.Language)
            .Include(b => b.Publisher)
            .Include(b => b.BookAuthors)
            .ThenInclude(ba => ba.Author)
            .Include(b => b.BookCategories)
            .ThenInclude(bc => bc.Category)
            .FirstOrDefaultAsync(b => b.Id == id, cancellationToken);

    public async Task<Book?> GetByIsbnAsync(string isbn, CancellationToken cancellationToken = default) =>
        await dbContext.Books.FirstOrDefaultAsync(b => b.Isbn == isbn, cancellationToken);

    public async Task AddAsync(Book book, CancellationToken cancellationToken = default) =>
        await dbContext.Books.AddAsync(book, cancellationToken);

    public void Update(Book book) => dbContext.Books.Update(book);

    public void Remove(Book book) => dbContext.Books.Remove(book);

    public void RemoveCopy(BookCopy copy) => dbContext.BookCopies.Remove(copy);

    public async Task<BookCopy?> GetCopyByBarcodeAsync(string barcode, CancellationToken cancellationToken = default) =>
        await dbContext.BookCopies.FirstOrDefaultAsync(c => c.Barcode == barcode, cancellationToken);

    public Task<BookCopy?> GetCopyByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        dbContext.BookCopies.FirstOrDefaultAsync(c => c.Id == id, cancellationToken);

    public async Task<IReadOnlyList<BookCopy>> GetCopiesByBookIdAsync(
        Guid bookId,
        CancellationToken cancellationToken = default) =>
        await dbContext.BookCopies
            .Where(c => c.BookId == bookId)
            .OrderBy(c => c.Barcode)
            .ToListAsync(cancellationToken);

    public async Task AddCopyAsync(BookCopy copy, CancellationToken cancellationToken = default) =>
        await dbContext.BookCopies.AddAsync(copy, cancellationToken);

    public Task SaveChangesAsync(CancellationToken cancellationToken = default) =>
        dbContext.SaveChangesWithConflictTranslationAsync(cancellationToken);

    public async Task ExecuteInTransactionAsync(
        Func<CancellationToken, Task> action,
        CancellationToken cancellationToken = default)
    {
        var strategy = dbContext.Database.CreateExecutionStrategy();
        await strategy.ExecuteAsync(async () =>
        {
            await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);
            try
            {
                await action(cancellationToken);
                await dbContext.SaveChangesWithConflictTranslationAsync(cancellationToken);
                await transaction.CommitAsync(cancellationToken);
            }
            catch
            {
                await transaction.RollbackAsync(cancellationToken);
                throw;
            }
        });
    }
}