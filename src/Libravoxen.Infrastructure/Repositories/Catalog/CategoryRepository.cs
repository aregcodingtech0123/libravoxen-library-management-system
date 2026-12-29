using Libravoxen.Application.Catalog.Categories;
using Libravoxen.Application.Common.Pagination;
using Libravoxen.Domain.Entities;
using Libravoxen.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Libravoxen.Infrastructure.Repositories.Catalog;

public class CategoryRepository(LibravoxenDbContext dbContext) : ICategoryRepository
{
    public async Task<PagedList<Category>> ListAsync(
        int skip,
        int take,
        bool filterByParent,
        Guid? parentCategoryId,
        CancellationToken cancellationToken = default)
    {
        var query = dbContext.Categories.AsQueryable();
        if (filterByParent)
        {
            query = query.Where(c => c.ParentCategoryId == parentCategoryId);
        }

        var totalCount = await query.CountAsync(cancellationToken);
        var items = await query
            .OrderBy(c => c.ParentCategoryId)
            .ThenBy(c => c.SortOrder)
            .ThenBy(c => c.Name)
            .ThenBy(c => c.Id)
            .Skip(skip)
            .Take(take)
            .ToListAsync(cancellationToken);

        return new PagedList<Category>(items, totalCount);
    }

    public Task<Category?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        dbContext.Categories.FirstOrDefaultAsync(c => c.Id == id, cancellationToken);

    public async Task<Guid?> GetParentIdAsync(Guid categoryId, CancellationToken cancellationToken = default)
    {
        var parentId = await dbContext.Categories
            .Where(c => c.Id == categoryId)
            .Select(c => c.ParentCategoryId)
            .FirstOrDefaultAsync(cancellationToken);

        return parentId;
    }

    public async Task<IReadOnlyList<Guid>> GetCategoryFilterIdsAsync(
        Guid categoryId,
        bool includeDescendants,
        CancellationToken cancellationToken = default)
    {
        if (!includeDescendants)
        {
            return [categoryId];
        }

        var result = new HashSet<Guid> { categoryId };
        var frontier = new List<Guid> { categoryId };

        while (frontier.Count > 0)
        {
            var children = await dbContext.Categories
                .Where(c => c.ParentCategoryId != null && frontier.Contains(c.ParentCategoryId.Value))
                .Select(c => new { c.Id, c.IsActive })
                .ToListAsync(cancellationToken);

            frontier.Clear();
            foreach (var child in children)
            {
                frontier.Add(child.Id);
                if (child.IsActive)
                {
                    result.Add(child.Id);
                }
            }
        }

        return result.ToList();
    }

    public Task<bool> ExistsAsync(Guid id, CancellationToken cancellationToken = default) =>
        dbContext.Categories.AnyAsync(c => c.Id == id, cancellationToken);

    public Task<bool> HasSiblingWithNameAsync(
        Guid? parentCategoryId,
        string name,
        Guid? excludingCategoryId,
        CancellationToken cancellationToken = default)
    {
        var normalized = name.Trim();
        return dbContext.Categories.AnyAsync(
            c => c.ParentCategoryId == parentCategoryId
                && c.Name == normalized
                && (excludingCategoryId == null || c.Id != excludingCategoryId),
            cancellationToken);
    }

    public Task AddAsync(Category category, CancellationToken cancellationToken = default) =>
        dbContext.Categories.AddAsync(category, cancellationToken).AsTask();

    public void Update(Category category) => dbContext.Categories.Update(category);

    public Task SaveChangesAsync(CancellationToken cancellationToken = default) =>
        dbContext.SaveChangesWithConflictTranslationAsync(cancellationToken);
}