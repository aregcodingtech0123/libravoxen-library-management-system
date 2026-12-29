namespace Libravoxen.Domain.Entities;

public class Author
{
    public Guid Id { get; set; }

    public required string DisplayName { get; set; }

    public required string NormalizedName { get; set; }

    public ICollection<BookAuthor> BookAuthors { get; set; } = new List<BookAuthor>();
}