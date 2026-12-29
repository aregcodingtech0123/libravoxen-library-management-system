namespace Libravoxen.Domain.Entities;

public class Language
{
    public Guid Id { get; set; }

    /// <summary>Language code (ISO 639-1 two-letter or ISO 639-2 <c>und</c> for undetermined).</summary>
    public required string IsoCode { get; set; }

    public required string DisplayName { get; set; }

    public string? NativeName { get; set; }

    public ICollection<Book> Books { get; set; } = new List<Book>();
}