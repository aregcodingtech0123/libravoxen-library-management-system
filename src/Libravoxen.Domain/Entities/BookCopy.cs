namespace Libravoxen.Domain.Entities;

/// <summary>
/// One physical unit that can be lent. Identified by a unique <see cref="Barcode"/>.
/// Availability is determined by active loans (introduced in M4), not stored here.
/// </summary>
public class BookCopy
{
    public Guid Id { get; set; }

    public Guid BookId { get; set; }

    public Book Book { get; set; } = null!;

    public required string Barcode { get; set; }
}