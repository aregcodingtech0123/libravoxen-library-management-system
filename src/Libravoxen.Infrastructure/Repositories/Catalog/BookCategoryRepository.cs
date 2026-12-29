using Libravoxen.Application.Catalog.Relationships;
using Libravoxen.Domain.Entities;
using Libravoxen.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Libravoxen.Infrastructure.Repositories.Catalog;

public class BookCategoryRepository(LibravoxenDbContext dbContext) : IBookCategoryRepository
{
    public async Task<IReadOnlyList<BookCategory>> ListByBookIdAsync(Guid bookId, CancellationToken cancellationToken = default) =>
        await dbContext.BookCategories
            .Include(bc => bc.Category)
            .Where(bc => bc.BookId == bookId)
            .ToListAsync(cancellationToken);

    public Task<BookCategory?> GetLinkAsync(Guid bookId, Guid categoryId, CancellationToken cancellationToken = default) =>
        dbContext.BookCategories.FirstOrDefaultAsync(
            bc => bc.BookId == bookId && bc.CategoryId == categoryId,
            cancellationToken);

    public Task AddAsync(BookCategory link, CancellationToken cancellationToken = default) =>
        dbContext.BookCategories.AddAsync(link, cancellationToken).AsTask();

    public void Remove(BookCategory link) => dbContext.BookCategories.Remove(link);

    public async Task ReplaceCategoriesForBookAsync(
        Guid bookId,
        IReadOnlyList<Guid> categoryIds,
        CancellationToken cancellationToken = default)
    {
        var existing = await dbContext.BookCategories
            .Where(bc => bc.BookId == bookId)
            .ToListAsync(cancellationToken);

        var desired = categoryIds.Distinct().ToHashSet();
        var remove = existing.Where(e => !desired.Contains(e.CategoryId)).ToList();
        if (remove.Count > 0)
        {
            dbContext.BookCategories.RemoveRange(remove);
        }

        var currentIds = existing.Select(e => e.CategoryId).ToHashSet();
        foreach (var categoryId in desired.Where(id => !currentIds.Contains(id)))
        {
            await dbContext.BookCategories.AddAsync(
                new BookCategory { BookId = bookId, CategoryId = categoryId },
                cancellationToken);
        }
    }

    public Task SaveChangesAsync(CancellationToken cancellationToken = default) =>
        dbContext.SaveChangesWithConflictTranslationAsync(cancellationToken);
}