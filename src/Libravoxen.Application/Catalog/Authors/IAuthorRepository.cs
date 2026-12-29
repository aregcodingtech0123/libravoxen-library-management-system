using Libravoxen.Application.Common.Pagination;
using Libravoxen.Domain.Entities;

namespace Libravoxen.Application.Catalog.Authors;

public interface IAuthorRepository
{
    Task<PagedList<Author>> ListAsync(int skip, int take, CancellationToken cancellationToken = default);

    Task<Author?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);

    Task<Author?> GetByNormalizedNameAsync(string normalizedName, CancellationToken cancellationToken = default);

    Task<bool> IsReferencedByBookAuthorAsync(Guid authorId, CancellationToken cancellationToken = default);

    Task AddAsync(Author author, CancellationToken cancellationToken = default);

    void Update(Author author);

    void Remove(Author author);

    Task SaveChangesAsync(CancellationToken cancellationToken = default);
}