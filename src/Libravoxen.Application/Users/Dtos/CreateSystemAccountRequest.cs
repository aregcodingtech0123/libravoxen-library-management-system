using System.ComponentModel.DataAnnotations;

namespace Libravoxen.Application.Users.Dtos;

public class CreateSystemAccountRequest
{
    [Required]
    [MaxLength(200)]
    public string DisplayName { get; set; } = string.Empty;

    [Required]
    [EmailAddress]
    public string Email { get; set; } = string.Empty;

    [Required]
    [MinLength(12)]
    public string Password { get; set; } = string.Empty;
}