using Libravoxen.Application.Catalog.Relationships.Dtos;

namespace Libravoxen.Application.Catalog.Relationships;

public interface IBookAuthorService
{
    Task<IReadOnlyList<BookAuthorAssignmentDto>> ListAuthorsAsync(Guid bookId, CancellationToken cancellationToken = default);

    Task AssignAuthorAsync(Guid bookId, Guid authorId, int authorOrder, CancellationToken cancellationToken = default);

    Task ChangeAuthorOrderAsync(Guid bookId, Guid authorId, int authorOrder, CancellationToken cancellationToken = default);

    Task RemoveAuthorAsync(Guid bookId, Guid authorId, CancellationToken cancellationToken = default);
}