using Libravoxen.Application.Identity;
using Libravoxen.Infrastructure.Options;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Libravoxen.Infrastructure.Identity;

public class IdentityBootstrap(
    RoleManager<IdentityRole<Guid>> roleManager,
    UserManager<ApplicationUser> userManager,
    IOptions<BootstrapAdminOptions> bootstrapOptions,
    ILogger<IdentityBootstrap> logger) : IIdentityBootstrap
{
    public async Task InitializeAsync(CancellationToken cancellationToken = default)
    {
        await EnsureRolesAsync(cancellationToken);

        if (await HasActiveAdminAsync(cancellationToken))
        {
            return;
        }

        var options = bootstrapOptions.Value;
        if (string.IsNullOrWhiteSpace(options.Email)
            || string.IsNullOrWhiteSpace(options.Password)
            || string.IsNullOrWhiteSpace(options.DisplayName))
        {
            throw new InvalidOperationException(
                "No active administrator account exists. Configure BootstrapAdmin:Email, " +
                "BootstrapAdmin:Password, and BootstrapAdmin:DisplayName (for example via User Secrets) " +
                "before starting the application.");
        }

        var email = options.Email.Trim();
        var displayName = options.DisplayName.Trim();
        var existing = await userManager.FindByEmailAsync(email);
        if (existing is not null)
        {
            if (!existing.IsActive)
            {
                throw new InvalidOperationException(
                    "The configured bootstrap administrator account exists but is inactive. " +
                    "Reactivate the account manually or use a different email.");
            }

            if (!await userManager.IsInRoleAsync(existing, RoleNames.Admin))
            {
                var roleResult = await userManager.AddToRoleAsync(existing, RoleNames.Admin);
                if (!roleResult.Succeeded)
                {
                    throw new InvalidOperationException(
                        "Failed to assign the Admin role to the existing bootstrap account.");
                }
            }

            logger.LogInformation("Bootstrap administrator account already exists; skipping creation.");
            return;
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

        var createResult = await userManager.CreateAsync(user, options.Password);
        if (!createResult.Succeeded)
        {
            throw new InvalidOperationException(
                "Failed to create the bootstrap administrator account. " +
                "Verify the password meets the configured Identity password requirements.");
        }

        var assignResult = await userManager.AddToRoleAsync(user, RoleNames.Admin);
        if (!assignResult.Succeeded)
        {
            throw new InvalidOperationException("Failed to assign the Admin role to the bootstrap administrator.");
        }

        logger.LogInformation("Created bootstrap administrator account for {Email}.", email);
    }

    private async Task EnsureRolesAsync(CancellationToken cancellationToken)
    {
        foreach (var roleName in new[] { RoleNames.Admin, RoleNames.Librarian })
        {
            if (!await roleManager.RoleExistsAsync(roleName))
            {
                var result = await roleManager.CreateAsync(new IdentityRole<Guid>
                {
                    Id = Guid.NewGuid(),
                    Name = roleName,
                    NormalizedName = roleName.ToUpperInvariant()
                });

                if (!result.Succeeded)
                {
                    throw new InvalidOperationException($"Failed to create role '{roleName}'.");
                }
            }
        }
    }

    private async Task<bool> HasActiveAdminAsync(CancellationToken cancellationToken)
    {
        var admins = await userManager.GetUsersInRoleAsync(RoleNames.Admin);
        return admins.Any(u => u.IsActive);
    }
}