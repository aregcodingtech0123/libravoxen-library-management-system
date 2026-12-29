using Libravoxen.Application.Catalog.Relationships;
using Libravoxen.Domain.Entities;
using Libravoxen.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Libravoxen.Infrastructure.Repositories.Catalog;

public class BookAuthorRepository(LibravoxenDbContext dbContext) : IBookAuthorRepository
{
    public async Task<IReadOnlyList<BookAuthor>> ListByBookIdAsync(Guid bookId, CancellationToken cancellationToken = default) =>
        await dbContext.BookAuthors
            .Include(ba => ba.Author)
            .Where(ba => ba.BookId == bookId)
            .ToListAsync(cancellationToken);

    public Task<BookAuthor?> GetLinkAsync(Guid bookId, Guid authorId, CancellationToken cancellationToken = default) =>
        dbContext.BookAuthors.FirstOrDefaultAsync(ba => ba.BookId == bookId && ba.AuthorId == authorId, cancellationToken);

    public Task<BookAuthor?> GetByBookAndOrderAsync(Guid bookId, int authorOrder, CancellationToken cancellationToken = default) =>
        dbContext.BookAuthors.FirstOrDefaultAsync(ba => ba.BookId == bookId && ba.AuthorOrder == authorOrder, cancellationToken);

    public Task<int> CountByBookIdAsync(Guid bookId, CancellationToken cancellationToken = default) =>
        dbContext.BookAuthors.CountAsync(ba => ba.BookId == bookId, cancellationToken);

    public Task AddAsync(BookAuthor link, CancellationToken cancellationToken = default) =>
        dbContext.BookAuthors.AddAsync(link, cancellationToken).AsTask();

    public void Remove(BookAuthor link) => dbContext.BookAuthors.Remove(link);

    public void Update(BookAuthor link) => dbContext.BookAuthors.Update(link);

    public async Task ChangeAuthorOrderSafelyAsync(
        BookAuthor link,
        int newOrder,
        BookAuthor? occupantToSwap,
        CancellationToken cancellationToken = default)
    {
        if (occupantToSwap is null)
        {
            link.AuthorOrder = newOrder;
            return;
        }

        var strategy = dbContext.Database.CreateExecutionStrategy();
        await strategy.ExecuteAsync(async () =>
        {
            await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);
            var previousOrder = link.AuthorOrder;
            var tempOrder = await dbContext.BookAuthors
                .Where(ba => ba.BookId == link.BookId)
                .Select(ba => ba.AuthorOrder)
                .MaxAsync(cancellationToken) + 1;

            occupantToSwap.AuthorOrder = tempOrder;
            await dbContext.SaveChangesAsync(cancellationToken);

            link.AuthorOrder = newOrder;
            await dbContext.SaveChangesAsync(cancellationToken);

            occupantToSwap.AuthorOrder = previousOrder;
            await dbContext.SaveChangesAsync(cancellationToken);

            await transaction.CommitAsync(cancellationToken);
        });
    }

    public async Task ReplaceAuthorsForBookAsync(
        Guid bookId,
        IReadOnlyList<Guid> orderedAuthorIds,
        CancellationToken cancellationToken = default)
    {
        var existing = await dbContext.BookAuthors
            .Where(ba => ba.BookId == bookId)
            .ToListAsync(cancellationToken);

        var tempOrder = (existing.Count == 0 ? 0 : existing.Max(ba => ba.AuthorOrder)) + 1000;
        foreach (var link in existing)
        {
            link.AuthorOrder = tempOrder++;
        }

        if (existing.Count > 0)
        {
            await dbContext.SaveChangesAsync(cancellationToken);
        }

        var desiredIds = orderedAuthorIds.ToList();
        var remove = existing.Where(e => !desiredIds.Contains(e.AuthorId)).ToList();
        if (remove.Count > 0)
        {
            dbContext.BookAuthors.RemoveRange(remove);
            await dbContext.SaveChangesAsync(cancellationToken);
        }

        var remainingIds = existing.Select(e => e.AuthorId).Except(remove.Select(r => r.AuthorId)).ToHashSet();
        tempOrder = (existing.Count == 0 ? 0 : existing.Max(ba => ba.AuthorOrder)) + 2000;
        foreach (var authorId in desiredIds.Where(id => !remainingIds.Contains(id)))
        {
            await dbContext.BookAuthors.AddAsync(
                new BookAuthor { BookId = bookId, AuthorId = authorId, AuthorOrder = tempOrder++ },
                cancellationToken);
        }

        if (desiredIds.Any(id => !remainingIds.Contains(id)))
        {
            await dbContext.SaveChangesAsync(cancellationToken);
        }

        for (var i = 0; i < desiredIds.Count; i++)
        {
            var link = await dbContext.BookAuthors
                .SingleAsync(ba => ba.BookId == bookId && ba.AuthorId == desiredIds[i], cancellationToken);
            link.AuthorOrder = i + 1;
        }

        if (desiredIds.Count > 0)
        {
            await dbContext.SaveChangesAsync(cancellationToken);
        }
    }

    public Task SaveChangesAsync(CancellationToken cancellationToken = default) =>
        dbContext.SaveChangesWithConflictTranslationAsync(cancellationToken);
}