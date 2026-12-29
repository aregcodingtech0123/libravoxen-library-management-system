using Libravoxen.Domain.Entities;

namespace Libravoxen.Application.Catalog.Relationships;

public interface IBookCategoryRepository
{
    Task<IReadOnlyList<BookCategory>> ListByBookIdAsync(Guid bookId, CancellationToken cancellationToken = default);

    Task<BookCategory?> GetLinkAsync(Guid bookId, Guid categoryId, CancellationToken cancellationToken = default);

    Task AddAsync(BookCategory link, CancellationToken cancellationToken = default);

    void Remove(BookCategory link);

    Task ReplaceCategoriesForBookAsync(Guid bookId, IReadOnlyList<Guid> categoryIds, CancellationToken cancellationToken = default);

    Task SaveChangesAsync(CancellationToken cancellationToken = default);
}