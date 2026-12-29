using Libravoxen.Application.Catalog.Categories.Dtos;
using Libravoxen.Application.Common.Pagination;

namespace Libravoxen.Application.Catalog.Categories;

public interface ICategoryService
{
    Task<PagedResult<CategoryDto>> ListAsync(
        int page,
        int pageSize,
        bool filterByParent,
        Guid? parentCategoryId,
        CancellationToken cancellationToken = default);

    Task<CategoryDto> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);

    Task<CategoryDto> CreateAsync(CreateCategoryRequest request, CancellationToken cancellationToken = default);

    Task<CategoryDto> UpdateAsync(Guid id, UpdateCategoryRequest request, CancellationToken cancellationToken = default);

    Task<CategoryDto> MoveParentAsync(Guid id, MoveCategoryParentRequest request, CancellationToken cancellationToken = default);

    Task DeactivateAsync(Guid id, CancellationToken cancellationToken = default);

    Task ReactivateAsync(Guid id, CancellationToken cancellationToken = default);
}