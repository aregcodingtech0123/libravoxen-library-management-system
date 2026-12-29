namespace Libravoxen.Domain.Entities;

public class Category
{
    public Guid Id { get; set; }

    public Guid? ParentCategoryId { get; set; }

    public Category? ParentCategory { get; set; }

    public ICollection<Category> ChildCategories { get; set; } = new List<Category>();

    public required string Name { get; set; }

    public int SortOrder { get; set; }

    public bool IsActive { get; set; } = true;

    public ICollection<BookCategory> BookCategories { get; set; } = new List<BookCategory>();
}