namespace Libravoxen.Application.Members.Dtos;

public record MemberDto(
    Guid Id,
    string MemberNumber,
    string FirstName,
    string LastName,
    string Email,
    bool IsActive,
    DateTime JoinedAtUtc);