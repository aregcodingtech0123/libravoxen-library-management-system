namespace Libravoxen.Domain.Entities;

/// <summary>
/// Catalog record for a title (metadata shared by all physical copies).
/// </summary>
public class Book
{
    public Guid Id { get; set; }

    public required string Title { get; set; }

    public required string Isbn { get; set; }

    public required string Author { get; set; }

    public int? PublicationYear { get; set; }

    public ICollection<BookCopy> Copies { get; set; } = new List<BookCopy>();
}