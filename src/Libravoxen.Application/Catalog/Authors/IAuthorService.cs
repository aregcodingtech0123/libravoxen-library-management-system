using Libravoxen.Application.Catalog.Authors.Dtos;
using Libravoxen.Application.Common.Pagination;

namespace Libravoxen.Application.Catalog.Authors;

public interface IAuthorService
{
    Task<PagedResult<AuthorDto>> ListAsync(int page, int pageSize, CancellationToken cancellationToken = default);

    Task<AuthorDto> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);

    Task<AuthorDto> CreateAsync(CreateAuthorRequest request, CancellationToken cancellationToken = default);

    Task<AuthorDto> UpdateAsync(Guid id, UpdateAuthorRequest request, CancellationToken cancellationToken = default);

    Task DeleteAsync(Guid id, CancellationToken cancellationToken = default);
}