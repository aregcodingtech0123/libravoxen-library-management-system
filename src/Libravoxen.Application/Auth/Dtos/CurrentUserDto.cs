namespace Libravoxen.Application.Auth.Dtos;

public class CurrentUserDto
{
    public Guid Id { get; init; }
    public required string DisplayName { get; init; }
    public required string Email { get; init; }
    public required IReadOnlyList<string> Roles { get; init; }
}