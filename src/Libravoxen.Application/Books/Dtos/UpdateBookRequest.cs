using System.ComponentModel.DataAnnotations;

namespace Libravoxen.Application.Books.Dtos;

/// <summary>Full catalog replacement for an existing book (PUT). All collections represent the complete desired state.</summary>
public class UpdateBookRequest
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

    /// <summary>Complete desired author list; omitting the property is invalid (use an empty array only when <see cref="BibliographicIncomplete"/> is true).</summary>
    [Required]
    public List<Guid>? AuthorIds { get; set; }

    /// <summary>Complete desired category list; omitting the property is invalid (an empty array clears all categories).</summary>
    [Required]
    public List<Guid>? CategoryIds { get; set; }

    public bool BibliographicIncomplete { get; set; }
}