using Libravoxen.Application.Common.Pagination;
using Libravoxen.Domain.Entities;

namespace Libravoxen.Application.Books;

public interface IBookRepository
{
    Task<PagedList<Book>> ListAsync(
        BookSearchCriteria criteria,
        int skip,
        int take,
        CancellationToken cancellationToken = default);

    Task<Book?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);

    Task<Book?> GetByIsbnAsync(string isbn, CancellationToken cancellationToken = default);

    Task AddAsync(Book book, CancellationToken cancellationToken = default);

    void Update(Book book);

    void Remove(Book book);

    void RemoveCopy(BookCopy copy);

    Task<BookCopy?> GetCopyByBarcodeAsync(string barcode, CancellationToken cancellationToken = default);

    Task<BookCopy?> GetCopyByIdAsync(Guid id, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<BookCopy>> GetCopiesByBookIdAsync(Guid bookId, CancellationToken cancellationToken = default);

    Task AddCopyAsync(BookCopy copy, CancellationToken cancellationToken = default);

    Task SaveChangesAsync(CancellationToken cancellationToken = default);

    Task ExecuteInTransactionAsync(Func<CancellationToken, Task> action, CancellationToken cancellationToken = default);
}