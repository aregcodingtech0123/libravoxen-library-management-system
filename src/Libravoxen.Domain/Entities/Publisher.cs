namespace Libravoxen.Domain.Entities;

public class Publisher
{
    public Guid Id { get; set; }

    public required string Name { get; set; }

    public required string NormalizedName { get; set; }

    public ICollection<Book> Books { get; set; } = new List<Book>();
}