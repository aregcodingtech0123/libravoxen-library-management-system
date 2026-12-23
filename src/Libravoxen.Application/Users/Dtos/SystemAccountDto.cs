namespace Libravoxen.Application.Users.Dtos;

public class SystemAccountDto
{
    public Guid Id { get; init; }
    public required string DisplayName { get; init; }
    public required string Email { get; init; }
    public required string Role { get; init; }
    public bool IsActive { get; init; }
}