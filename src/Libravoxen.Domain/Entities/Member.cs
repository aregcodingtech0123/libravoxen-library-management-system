namespace Libravoxen.Domain.Entities;

public class Member
{
    public Guid Id { get; set; }

    public required string MemberNumber { get; set; }

    public required string FirstName { get; set; }

    public required string LastName { get; set; }

    public required string Email { get; set; }

    public bool IsActive { get; set; } = true;

    public DateTime JoinedAtUtc { get; set; }
}