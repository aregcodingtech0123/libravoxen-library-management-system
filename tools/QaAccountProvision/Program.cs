using System.Runtime.InteropServices;
using System.Security;
using Libravoxen.Application.Identity;
using Libravoxen.Infrastructure;
using Libravoxen.Infrastructure.Identity;
using Libravoxen.Infrastructure.Persistence;
using Libravoxen.Infrastructure.Qa;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

const string QaAdminEmail = "qa-admin@libravoxen.local";
const string QaAdminDisplayName = "QA Admin";
const string QaLibrarianEmail = "qa-librarian@libravoxen.local";
const string QaLibrarianDisplayName = "QA Librarian";

const string AdminPasswordEnvVar = "LIBRAVOXEN_QA_ADMIN_PASSWORD";
const string LibrarianPasswordEnvVar = "LIBRAVOXEN_QA_LIBRARIAN_PASSWORD";

if (!args.Contains("--qa", StringComparer.OrdinalIgnoreCase))
{
    Console.Error.WriteLine("Refusing to run: pass --qa to select the dedicated QA environment.");
    return 1;
}

var verifyOnly = args.Contains("--verify-only", StringComparer.OrdinalIgnoreCase);

try
{
    var apiContentRoot = ResolveApiContentRoot();
    var connectionString = BuildQaConnectionString();
    QaDatabasePaths.EnsureQaConnectionIsolated(connectionString, apiContentRoot);

    await using var provider = BuildServiceProvider(apiContentRoot, connectionString);
    await using var scope = provider.CreateAsyncScope();

    var db = scope.ServiceProvider.GetRequiredService<LibravoxenDbContext>();
    await db.Database.MigrateAsync();

    var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole<Guid>>>();
    await EnsureRolesAsync(roleManager);

    var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();

    if (verifyOnly)
    {
        return await VerifyAccountsAsync(userManager);
    }

    var adminExit = await ProvisionAccountAsync(
        userManager,
        QaAdminEmail,
        QaAdminDisplayName,
        RoleNames.Admin,
        AdminPasswordEnvVar,
        "QA administrator");
    if (adminExit != 0)
    {
        return adminExit;
    }

    var librarianExit = await ProvisionAccountAsync(
        userManager,
        QaLibrarianEmail,
        QaLibrarianDisplayName,
        RoleNames.Librarian,
        LibrarianPasswordEnvVar,
        "QA librarian");
    if (librarianExit != 0)
    {
        return librarianExit;
    }

    return await VerifyAccountsAsync(userManager);
}
catch (Exception ex)
{
    Console.Error.WriteLine(ex.Message);
    return 1;
}

static string ResolveApiContentRoot() =>
    Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "src", "Libravoxen.Api"));

static string BuildQaConnectionString()
{
    var qaPath = QaDatabasePaths.GetDefaultQaDatabasePath();
    Directory.CreateDirectory(QaDatabasePaths.GetDefaultQaDatabaseDirectory());
    return $"Data Source={qaPath}";
}

static ServiceProvider BuildServiceProvider(string apiContentRoot, string connectionString)
{
    var configuration = new ConfigurationBuilder()
        .SetBasePath(apiContentRoot)
        .AddJsonFile("appsettings.json", optional: false)
        .AddJsonFile("appsettings.QA.json", optional: false)
        .AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:DefaultConnection"] = connectionString
        })
        .Build();

    var services = new ServiceCollection();
    services.AddLogging();
    services.AddInfrastructure(configuration);
    return services.BuildServiceProvider();
}

static async Task EnsureRolesAsync(RoleManager<IdentityRole<Guid>> roleManager)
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

static async Task<int> ProvisionAccountAsync(
    UserManager<ApplicationUser> userManager,
    string email,
    string displayName,
    string role,
    string passwordEnvironmentVariable,
    string label)
{
    var existing = await userManager.FindByEmailAsync(email);
    if (existing is not null)
    {
        if (!existing.IsActive)
        {
            Console.Error.WriteLine(
                $"{label} account exists but is inactive. Reactivate manually if intended.");
            return 1;
        }

        if (!await userManager.IsInRoleAsync(existing, role))
        {
            var assign = await userManager.AddToRoleAsync(existing, role);
            if (!assign.Succeeded)
            {
                Console.Error.WriteLine($"Failed to assign {role} role to existing {label} account.");
                return 1;
            }

            Console.WriteLine($"Assigned {role} role to existing {label} account.");
        }
        else
        {
            Console.WriteLine($"{label} account already exists; password unchanged.");
        }

        return 0;
    }

    var password = ResolveNewAccountPassword(label, passwordEnvironmentVariable);
    var user = new ApplicationUser
    {
        Id = Guid.NewGuid(),
        UserName = email,
        Email = email,
        DisplayName = displayName,
        IsActive = true,
        EmailConfirmed = true
    };

    var createResult = await userManager.CreateAsync(user, password);
    if (!createResult.Succeeded)
    {
        Console.Error.WriteLine($"Failed to create {label} account:");
        foreach (var error in createResult.Errors)
        {
            Console.Error.WriteLine($"  {error.Code}: {error.Description}");
        }

        return 1;
    }

    var roleResult = await userManager.AddToRoleAsync(user, role);
    if (!roleResult.Succeeded)
    {
        Console.Error.WriteLine($"Failed to assign {role} role to new {label} account.");
        return 1;
    }

    Console.WriteLine($"Created {label} account.");
    return 0;
}

static string ResolveNewAccountPassword(string label, string environmentVariable)
{
    var fromEnvironment = Environment.GetEnvironmentVariable(environmentVariable);
    if (!string.IsNullOrEmpty(fromEnvironment))
    {
        return fromEnvironment;
    }

    if (Console.IsInputRedirected)
    {
        Console.Error.WriteLine(
            $"Set {environmentVariable} for non-interactive provisioning, or run in an interactive terminal.");
        throw new InvalidOperationException("Password input unavailable.");
    }

    var password = PromptForPassword($"Enter password for {label}: ");
    var confirm = PromptForPassword("Confirm password: ");
    if (password != confirm)
    {
        throw new InvalidOperationException("Passwords do not match.");
    }

    return password;
}

static async Task<int> VerifyAccountsAsync(UserManager<ApplicationUser> userManager)
{
    var exit = 0;
    exit = Math.Max(exit, await VerifyAccountAsync(userManager, QaAdminEmail, RoleNames.Admin));
    exit = Math.Max(exit, await VerifyAccountAsync(userManager, QaLibrarianEmail, RoleNames.Librarian));
    return exit;
}

static async Task<int> VerifyAccountAsync(
    UserManager<ApplicationUser> userManager,
    string email,
    string expectedRole)
{
    var user = await userManager.FindByEmailAsync(email);
    if (user is null)
    {
        Console.Error.WriteLine($"No account found for {email}.");
        return 1;
    }

    var inRole = await userManager.IsInRoleAsync(user, expectedRole);
    Console.WriteLine($"Email: {user.Email}");
    Console.WriteLine($"Display name: {user.DisplayName}");
    Console.WriteLine($"Active: {(user.IsActive ? "yes" : "no")}");
    Console.WriteLine($"Role {expectedRole}: {(inRole ? "yes" : "no")}");

    if (!user.IsActive || !inRole)
    {
        return 1;
    }

    return 0;
}

static string PromptForPassword(string prompt)
{
    Console.Write(prompt);
    var secure = new SecureString();
    while (true)
    {
        var key = Console.ReadKey(intercept: true);
        if (key.Key is ConsoleKey.Enter)
        {
            Console.WriteLine();
            break;
        }

        if (key.Key is ConsoleKey.Backspace)
        {
            if (secure.Length > 0)
            {
                secure.RemoveAt(secure.Length - 1);
                Console.Write("\b \b");
            }

            continue;
        }

        if (!char.IsControl(key.KeyChar))
        {
            secure.AppendChar(key.KeyChar);
            Console.Write('*');
        }
    }

    var ptr = Marshal.SecureStringToBSTR(secure);
    try
    {
        return Marshal.PtrToStringBSTR(ptr) ?? string.Empty;
    }
    finally
    {
        Marshal.ZeroFreeBSTR(ptr);
        secure.Dispose();
    }
}