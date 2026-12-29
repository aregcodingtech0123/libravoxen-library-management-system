namespace Libravoxen.Application.Catalog.Categories.Dtos;

public record CategoryDto(
    Guid Id,
    Guid? ParentCategoryId,
    string Name,
    int SortOrder,
    bool IsActive);