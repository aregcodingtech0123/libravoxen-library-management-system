namespace Libravoxen.Domain.Entities;

/// <summary>
/// Catalog record for a title (metadata shared by all physical copies).
/// C2 intermediate: scalar <see cref="Author"/> retained until migration 3 removes it.
/// </summary>
public class Book
{
    public Guid Id { get; set; }

    public required string Title { get; set; }

    public required string Isbn { get; set; }

    /// <summary>Legacy scalar author column (dropped in M9 migration 3).</summary>
    public required string Author { get; set; }

    public int? PublicationYear { get; set; }

    public Guid? PublisherId { get; set; }

    public Publisher? Publisher { get; set; }

    public Guid LanguageId { get; set; }

    public Language Language { get; set; } = null!;

    /// <summary>Preserved legacy scalar author text from migration (M9.2).</summary>
    public string? LegacyAuthor { get; set; }

    public bool BibliographicIncomplete { get; set; }

    public bool RequiresAuthorReview { get; set; }

    public ICollection<BookCopy> Copies { get; set; } = new List<BookCopy>();

    public ICollection<BookAuthor> BookAuthors { get; set; } = new List<BookAuthor>();

    public ICollection<BookCategory> BookCategories { get; set; } = new List<BookCategory>();
}