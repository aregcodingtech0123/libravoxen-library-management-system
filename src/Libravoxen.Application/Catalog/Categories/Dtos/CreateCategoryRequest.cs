namespace Libravoxen.Application.Catalog.Categories.Dtos;

public class CreateCategoryRequest
{
    public required string Name { get; set; }

    public Guid? ParentCategoryId { get; set; }

    public int SortOrder { get; set; }
}