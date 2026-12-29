namespace Libravoxen.Domain.Entities;

/// <summary>
/// Join between <see cref="Book"/> and <see cref="Author"/>.
/// <see cref="AuthorOrder"/> = 1 is the primary author (M9.1 D4).
/// </summary>
public class BookAuthor
{
    public Guid BookId { get; set; }

    public Book Book { get; set; } = null!;

    public Guid AuthorId { get; set; }

    public Author Author { get; set; } = null!;

    public int AuthorOrder { get; set; }
}