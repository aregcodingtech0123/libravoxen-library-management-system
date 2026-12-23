using Libravoxen.Application.Common.Exceptions;
using Libravoxen.Application.Common.Pagination;
using Libravoxen.Application.Identity;
using Libravoxen.Application.Users;
using Libravoxen.Application.Users.Dtos;
using Libravoxen.Infrastructure.Identity;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Libravoxen.Infrastructure.Users;

public class SystemAccountService(UserManager<ApplicationUser> userManager) : ISystemAccountService
{
    public async Task<PagedResult<SystemAccountDto>> ListAsync(
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        var skip = PaginationValidator.CalculateSkip(page, pageSize);

        var query = userManager.Users
            .OrderBy(u => u.Email)
            .AsNoTracking();

        var totalCount = await query.CountAsync(cancellationToken);
        var users = await query
            .Skip(skip)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        var items = new List<SystemAccountDto>(users.Count);
        foreach (var user in users)
        {
            items.Add(await MapToDtoAsync(user));
        }

        return PaginationValidator.Create(items, page, pageSize, totalCount);
    }

    public async Task<SystemAccountDto> CreateLibrarianAsync(
        CreateSystemAccountRequest request,
        CancellationToken cancellationToken = default)
    {
        var email = request.Email.Trim();
        var displayName = request.DisplayName.Trim();

        if (await userManager.FindByEmailAsync(email) is not null)
        {
            throw new ConflictException($"An account with email '{email}' already exists.");
        }

        var user = new ApplicationUser
        {
            Id = Guid.NewGuid(),
            UserName = email,
            Email = email,
            DisplayName = displayName,
            IsActive = true,
            EmailConfirmed = true
        };

        var createResult = await userManager.CreateAsync(user, request.Password);
        if (!createResult.Succeeded)
        {
            var message = string.Join(" ", createResult.Errors.Select(e => e.Description));
            throw new ValidationException(string.IsNullOrWhiteSpace(message)
                ? "The account could not be created."
                : message);
        }

        var roleResult = await userManager.AddToRoleAsync(user, RoleNames.Librarian);
        if (!roleResult.Succeeded)
        {
            throw new ValidationException("The Librarian role could not be assigned to the new account.");
        }

        return await MapToDtoAsync(user);
    }

    public async Task DeactivateLibrarianAsync(
        Guid accountId,
        Guid actingUserId,
        CancellationToken cancellationToken = default)
    {
        if (accountId == actingUserId)
        {
            throw new ValidationException("You cannot deactivate your own account through this endpoint.");
        }

        var user = await userManager.FindByIdAsync(accountId.ToString())
            ?? throw new NotFoundException($"Account '{accountId}' was not found.");

        if (await userManager.IsInRoleAsync(user, RoleNames.Admin))
        {
            throw new ValidationException("Administrator accounts cannot be deactivated through this endpoint.");
        }

        if (!user.IsActive)
        {
            return;
        }

        user.IsActive = false;
        var result = await userManager.UpdateAsync(user);
        if (!result.Succeeded)
        {
            throw new ValidationException("The account could not be deactivated.");
        }

        var stampResult = await userManager.UpdateSecurityStampAsync(user);
        if (!stampResult.Succeeded)
        {
            throw new ValidationException("The account session could not be revoked.");
        }
    }

    private async Task<SystemAccountDto> MapToDtoAsync(ApplicationUser user)
    {
        var roles = await userManager.GetRolesAsync(user);
        var role = roles.SingleOrDefault()
            ?? throw new InvalidOperationException($"Account '{user.Id}' has no assigned role.");

        return new SystemAccountDto
        {
            Id = user.Id,
            DisplayName = user.DisplayName,
            Email = user.Email ?? user.UserName ?? string.Empty,
            Role = role,
            IsActive = user.IsActive
        };
    }
}