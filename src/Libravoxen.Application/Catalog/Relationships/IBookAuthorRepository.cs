using Libravoxen.Domain.Entities;

namespace Libravoxen.Application.Catalog.Relationships;

public interface IBookAuthorRepository
{
    Task<IReadOnlyList<BookAuthor>> ListByBookIdAsync(Guid bookId, CancellationToken cancellationToken = default);

    Task<BookAuthor?> GetLinkAsync(Guid bookId, Guid authorId, CancellationToken cancellationToken = default);

    Task<BookAuthor?> GetByBookAndOrderAsync(Guid bookId, int authorOrder, CancellationToken cancellationToken = default);

    Task<int> CountByBookIdAsync(Guid bookId, CancellationToken cancellationToken = default);

    Task AddAsync(BookAuthor link, CancellationToken cancellationToken = default);

    void Remove(BookAuthor link);

    void Update(BookAuthor link);

    /// <summary>
    /// Applies an order change when the target slot is occupied, using a temporary order to satisfy the unique (BookId, AuthorOrder) index.
    /// </summary>
    Task ChangeAuthorOrderSafelyAsync(
        BookAuthor link,
        int newOrder,
        BookAuthor? occupantToSwap,
        CancellationToken cancellationToken = default);

    Task ReplaceAuthorsForBookAsync(Guid bookId, IReadOnlyList<Guid> orderedAuthorIds, CancellationToken cancellationToken = default);

    Task SaveChangesAsync(CancellationToken cancellationToken = default);
}