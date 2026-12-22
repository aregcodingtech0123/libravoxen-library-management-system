using System.ComponentModel.DataAnnotations;

namespace Libravoxen.Application.Members.Dtos;

public class UpdateMemberRequest
{
    [Required]
    [MaxLength(32)]
    public string MemberNumber { get; set; } = string.Empty;

    [Required]
    [MaxLength(100)]
    public string FirstName { get; set; } = string.Empty;

    [Required]
    [MaxLength(100)]
    public string LastName { get; set; } = string.Empty;

    [Required]
    [EmailAddress]
    [MaxLength(256)]
    public string Email { get; set; } = string.Empty;
}