using Libravoxen.Application.Catalog.Publishers.Dtos;
using Libravoxen.Application.Common.Pagination;

namespace Libravoxen.Application.Catalog.Publishers;

public interface IPublisherService
{
    Task<PagedResult<PublisherDto>> ListAsync(int page, int pageSize, CancellationToken cancellationToken = default);

    Task<PublisherDto> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);

    Task<PublisherDto> CreateAsync(CreatePublisherRequest request, CancellationToken cancellationToken = default);

    Task<PublisherDto> UpdateAsync(Guid id, UpdatePublisherRequest request, CancellationToken cancellationToken = default);

    Task DeleteAsync(Guid id, CancellationToken cancellationToken = default);
}