using Libravoxen.Application.Auth;
using Libravoxen.Application.Auth.Dtos;
using Libravoxen.Application.Common.Exceptions;
using Libravoxen.Infrastructure.Identity;
using Microsoft.AspNetCore.Identity;
using System.Security.Claims;

namespace Libravoxen.Infrastructure.Auth;

public class AuthenticationService(
    UserManager<ApplicationUser> userManager,
    SignInManager<ApplicationUser> signInManager) : IAuthenticationService
{
    public async Task<bool> LoginAsync(LoginRequest request, CancellationToken cancellationToken = default)
    {
        var email = request.Email.Trim();
        var user = await userManager.FindByEmailAsync(email);

        if (user is null || !user.IsActive)
        {
            if (user is not null)
            {
                await signInManager.CheckPasswordSignInAsync(user, request.Password, lockoutOnFailure: true);
            }

            return false;
        }

        var result = await signInManager.PasswordSignInAsync(
            user,
            request.Password,
            isPersistent: false,
            lockoutOnFailure: true);

        return result.Succeeded;
    }

    public Task LogoutAsync(CancellationToken cancellationToken = default) =>
        signInManager.SignOutAsync();

    public async Task<CurrentUserDto?> GetCurrentUserAsync(CancellationToken cancellationToken = default)
    {
        var user = await userManager.GetUserAsync(signInManager.Context.User);
        if (user is null || !user.IsActive)
        {
            return null;
        }

        return await MapToCurrentUserAsync(user);
    }

    public async Task ChangePasswordAsync(
        Guid userId,
        ChangePasswordRequest request,
        CancellationToken cancellationToken = default)
    {
        var user = await userManager.FindByIdAsync(userId.ToString())
            ?? throw new NotFoundException("The current user account was not found.");

        if (!user.IsActive)
        {
            throw new ValidationException("The account is inactive.");
        }

        var result = await userManager.ChangePasswordAsync(user, request.CurrentPassword, request.NewPassword);
        if (!result.Succeeded)
        {
            var message = string.Join(
                " ",
                result.Errors.Select(e => e.Description));
            throw new ValidationException(string.IsNullOrWhiteSpace(message)
                ? "The password could not be changed."
                : message);
        }
    }

    internal async Task<CurrentUserDto> MapToCurrentUserAsync(ApplicationUser user)
    {
        var roles = await userManager.GetRolesAsync(user);
        return new CurrentUserDto
        {
            Id = user.Id,
            DisplayName = user.DisplayName,
            Email = user.Email ?? user.UserName ?? string.Empty,
            Roles = roles.OrderBy(r => r, StringComparer.Ordinal).ToList()
        };
    }

    public static Guid? GetUserId(ClaimsPrincipal principal)
    {
        var id = principal.FindFirstValue(ClaimTypes.NameIdentifier);
        return Guid.TryParse(id, out var guid) ? guid : null;
    }
}