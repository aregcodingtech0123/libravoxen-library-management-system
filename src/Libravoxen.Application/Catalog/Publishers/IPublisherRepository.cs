using Libravoxen.Application.Common.Pagination;
using Libravoxen.Domain.Entities;

namespace Libravoxen.Application.Catalog.Publishers;

public interface IPublisherRepository
{
    Task<PagedList<Publisher>> ListAsync(int skip, int take, CancellationToken cancellationToken = default);

    Task<Publisher?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);

    Task<Publisher?> GetByNormalizedNameAsync(string normalizedName, CancellationToken cancellationToken = default);

    Task<bool> IsReferencedByBookAsync(Guid publisherId, CancellationToken cancellationToken = default);

    Task AddAsync(Publisher publisher, CancellationToken cancellationToken = default);

    void Update(Publisher publisher);

    void Remove(Publisher publisher);

    Task SaveChangesAsync(CancellationToken cancellationToken = default);
}