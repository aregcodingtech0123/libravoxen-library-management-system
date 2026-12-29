using Libravoxen.Application.Catalog.Categories.Dtos;
using Libravoxen.Application.Common.Exceptions;
using Libravoxen.Application.Common.Pagination;
using Libravoxen.Domain.Entities;

namespace Libravoxen.Application.Catalog.Categories;

public class CategoryService(ICategoryRepository categoryRepository) : ICategoryService
{
    public async Task<PagedResult<CategoryDto>> ListAsync(
        int page,
        int pageSize,
        bool filterByParent,
        Guid? parentCategoryId,
        CancellationToken cancellationToken = default)
    {
        var skip = PaginationValidator.CalculateSkip(page, pageSize);
        var pageResult = await categoryRepository.ListAsync(skip, pageSize, filterByParent, parentCategoryId, cancellationToken);
        var items = pageResult.Items.Select(MapToDto).ToList();
        return PaginationValidator.Create(items, page, pageSize, pageResult.TotalCount);
    }

    public async Task<CategoryDto> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var category = await categoryRepository.GetByIdAsync(id, cancellationToken)
            ?? throw new NotFoundException($"Category '{id}' was not found.");

        return MapToDto(category);
    }

    public async Task<CategoryDto> CreateAsync(CreateCategoryRequest request, CancellationToken cancellationToken = default)
    {
        var name = ValidateName(request.Name);
        await ValidateParentExistsAsync(request.ParentCategoryId, cancellationToken);
        await EnsureSiblingNameIsUniqueAsync(request.ParentCategoryId, name, excludingCategoryId: null, cancellationToken);

        var category = new Category
        {
            Id = Guid.NewGuid(),
            Name = name,
            ParentCategoryId = request.ParentCategoryId,
            SortOrder = request.SortOrder,
            IsActive = true
        };

        await categoryRepository.AddAsync(category, cancellationToken);
        await categoryRepository.SaveChangesAsync(cancellationToken);

        return MapToDto(category);
    }

    public async Task<CategoryDto> UpdateAsync(
        Guid id,
        UpdateCategoryRequest request,
        CancellationToken cancellationToken = default)
    {
        var category = await categoryRepository.GetByIdAsync(id, cancellationToken)
            ?? throw new NotFoundException($"Category '{id}' was not found.");

        var name = ValidateName(request.Name);
        await EnsureSiblingNameIsUniqueAsync(category.ParentCategoryId, name, excludingCategoryId: id, cancellationToken);

        category.Name = name;
        category.SortOrder = request.SortOrder;
        categoryRepository.Update(category);
        await categoryRepository.SaveChangesAsync(cancellationToken);

        return MapToDto(category);
    }

    public async Task<CategoryDto> MoveParentAsync(
        Guid id,
        MoveCategoryParentRequest request,
        CancellationToken cancellationToken = default)
    {
        var category = await categoryRepository.GetByIdAsync(id, cancellationToken)
            ?? throw new NotFoundException($"Category '{id}' was not found.");

        var newParentId = request.ParentCategoryId;
        if (newParentId == id)
        {
            throw new ConflictException("A category cannot be its own parent.");
        }

        await ValidateParentExistsAsync(newParentId, cancellationToken);
        if (newParentId is not null)
        {
            await EnsureNotAncestorOfAsync(id, newParentId.Value, cancellationToken);
        }

        await EnsureSiblingNameIsUniqueAsync(newParentId, category.Name, excludingCategoryId: id, cancellationToken);

        category.ParentCategoryId = newParentId;
        categoryRepository.Update(category);
        await categoryRepository.SaveChangesAsync(cancellationToken);

        return MapToDto(category);
    }

    public async Task DeactivateAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var category = await categoryRepository.GetByIdAsync(id, cancellationToken)
            ?? throw new NotFoundException($"Category '{id}' was not found.");

        if (!category.IsActive)
        {
            return;
        }

        category.IsActive = false;
        categoryRepository.Update(category);
        await categoryRepository.SaveChangesAsync(cancellationToken);
    }

    public async Task ReactivateAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var category = await categoryRepository.GetByIdAsync(id, cancellationToken)
            ?? throw new NotFoundException($"Category '{id}' was not found.");

        if (category.IsActive)
        {
            return;
        }

        category.IsActive = true;
        categoryRepository.Update(category);
        await categoryRepository.SaveChangesAsync(cancellationToken);
    }

    private async Task ValidateParentExistsAsync(Guid? parentCategoryId, CancellationToken cancellationToken)
    {
        if (parentCategoryId is null)
        {
            return;
        }

        if (!await categoryRepository.ExistsAsync(parentCategoryId.Value, cancellationToken))
        {
            throw new NotFoundException($"Parent category '{parentCategoryId}' was not found.");
        }
    }

    private async Task EnsureNotAncestorOfAsync(Guid categoryId, Guid proposedParentId, CancellationToken cancellationToken)
    {
        var current = proposedParentId;
        while (true)
        {
            if (current == categoryId)
            {
                throw new ConflictException("Cannot move a category beneath one of its descendants.");
            }

            var parentId = await categoryRepository.GetParentIdAsync(current, cancellationToken);
            if (parentId is null)
            {
                return;
            }

            current = parentId.Value;
        }
    }

    private async Task EnsureSiblingNameIsUniqueAsync(
        Guid? parentCategoryId,
        string name,
        Guid? excludingCategoryId,
        CancellationToken cancellationToken)
    {
        if (await categoryRepository.HasSiblingWithNameAsync(parentCategoryId, name, excludingCategoryId, cancellationToken))
        {
            throw new ConflictException("A category with the same name already exists under this parent.");
        }
    }

    private static string ValidateName(string name)
    {
        var trimmed = name.Trim();
        if (string.IsNullOrEmpty(trimmed))
        {
            throw new ValidationException("Name is required.");
        }

        return trimmed;
    }

    private static CategoryDto MapToDto(Category category) =>
        new(category.Id, category.ParentCategoryId, category.Name, category.SortOrder, category.IsActive);
}