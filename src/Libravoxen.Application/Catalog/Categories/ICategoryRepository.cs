using Libravoxen.Application.Common.Pagination;
using Libravoxen.Domain.Entities;

namespace Libravoxen.Application.Catalog.Categories;

public interface ICategoryRepository
{
    Task<PagedList<Category>> ListAsync(
        int skip,
        int take,
        bool filterByParent,
        Guid? parentCategoryId,
        CancellationToken cancellationToken = default);

    Task<Category?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);

    Task<Guid?> GetParentIdAsync(Guid categoryId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Category ids used for book filtering: exact id only, or the id plus active descendants (M9.1 D8).
    /// </summary>
    Task<IReadOnlyList<Guid>> GetCategoryFilterIdsAsync(
        Guid categoryId,
        bool includeDescendants,
        CancellationToken cancellationToken = default);

    Task<bool> ExistsAsync(Guid id, CancellationToken cancellationToken = default);

    Task<bool> HasSiblingWithNameAsync(
        Guid? parentCategoryId,
        string name,
        Guid? excludingCategoryId,
        CancellationToken cancellationToken = default);

    Task AddAsync(Category category, CancellationToken cancellationToken = default);

    void Update(Category category);

    Task SaveChangesAsync(CancellationToken cancellationToken = default);
}