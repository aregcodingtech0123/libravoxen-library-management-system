using System.ComponentModel.DataAnnotations;

namespace Libravoxen.Application.Books.Dtos;

public class UpdateBookRequest
{
    [Required]
    [MaxLength(500)]
    public string Title { get; set; } = string.Empty;

    [Required]
    [MaxLength(32)]
    public string Isbn { get; set; } = string.Empty;

    [Required]
    [MaxLength(300)]
    public string Author { get; set; } = string.Empty;

    [Range(1000, 9999)]
    public int? PublicationYear { get; set; }
}