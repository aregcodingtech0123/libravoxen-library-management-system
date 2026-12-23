using Libravoxen.Application.Auth.Dtos;

namespace Libravoxen.Application.Auth;

public interface IAuthenticationService
{
    Task<bool> LoginAsync(LoginRequest request, CancellationToken cancellationToken = default);

    Task LogoutAsync(CancellationToken cancellationToken = default);

    Task<CurrentUserDto?> GetCurrentUserAsync(CancellationToken cancellationToken = default);

    Task ChangePasswordAsync(Guid userId, ChangePasswordRequest request, CancellationToken cancellationToken = default);
}