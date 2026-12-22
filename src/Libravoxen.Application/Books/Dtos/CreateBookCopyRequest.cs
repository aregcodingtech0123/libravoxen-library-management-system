using System.ComponentModel.DataAnnotations;

namespace Libravoxen.Application.Books.Dtos;

public class CreateBookCopyRequest
{
    [Required]
    [MaxLength(64)]
    public string Barcode { get; set; } = string.Empty;
}