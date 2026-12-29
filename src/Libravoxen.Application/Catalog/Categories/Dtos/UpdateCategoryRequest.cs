namespace Libravoxen.Application.Catalog.Categories.Dtos;

public class UpdateCategoryRequest
{
    public required string Name { get; set; }

    public int SortOrder { get; set; }
}