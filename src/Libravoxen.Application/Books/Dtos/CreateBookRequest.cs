using System.ComponentModel.DataAnnotations;

namespace Libravoxen.Application.Books.Dtos;

public class CreateBookRequest
{
    [Required]
    [MaxLength(500)]
    public string Title { get; set; } = string.Empty;

    [Required]
    [MaxLength(32)]
    public string Isbn { get; set; } = string.Empty;

    [Range(1000, 9999)]
    public int? PublicationYear { get; set; }

    public Guid? PublisherId { get; set; }

    [Required]
    public Guid LanguageId { get; set; }

    /// <summary>Author IDs in display order; index 0 becomes <c>AuthorOrder = 1</c>.</summary>
    [Required]
    public List<Guid>? AuthorIds { get; set; }

    [Required]
    public List<Guid>? CategoryIds { get; set; }

    public bool BibliographicIncomplete { get; set; }
}