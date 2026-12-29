using Libravoxen.Application.Books.Dtos;
using Libravoxen.Application.Common.Pagination;

namespace Libravoxen.Application.Books;

public interface IBookService
{
    Task<PagedResult<BookDto>> ListAsync(BookSearchCriteria criteria, CancellationToken cancellationToken = default);

    Task<BookDto> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);

    Task<BookDto> CreateAsync(CreateBookRequest request, CancellationToken cancellationToken = default);

    Task<BookDto> UpdateAsync(Guid id, UpdateBookRequest request, CancellationToken cancellationToken = default);

    Task DeleteAsync(Guid id, CancellationToken cancellationToken = default);

    Task<BookCopyDto> AddCopyAsync(Guid bookId, CreateBookCopyRequest request, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<BookCopyDto>> GetCopiesAsync(Guid bookId, CancellationToken cancellationToken = default);
}