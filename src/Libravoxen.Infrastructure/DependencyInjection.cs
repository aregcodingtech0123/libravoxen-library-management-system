using Libravoxen.Application.Auth;
using Libravoxen.Application.Common.Transactions;
using Libravoxen.Application.Catalog.Authors;
using Libravoxen.Application.Catalog.Categories;
using Libravoxen.Application.Catalog.Languages;
using Libravoxen.Application.Catalog.Publishers;
using Libravoxen.Application.Catalog.Relationships;
using Libravoxen.Application.Identity;
using Libravoxen.Application.Users;
using Libravoxen.Application.Books;
using Libravoxen.Application.Loans;
using Libravoxen.Application.Members;
using Libravoxen.Application.Reservations;
using Libravoxen.Infrastructure.Auth;
using Libravoxen.Infrastructure.Identity;
using Libravoxen.Infrastructure.Options;
using Libravoxen.Infrastructure.Persistence;
using Libravoxen.Infrastructure.Repositories;
using Libravoxen.Infrastructure.Repositories.Catalog;
using Libravoxen.Infrastructure.Users;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Libravoxen.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("DefaultConnection")
            ?? throw new InvalidOperationException(
                "Connection string 'DefaultConnection' is not configured.");

        var databaseOptions = configuration.GetSection(DatabaseOptions.SectionName).Get<DatabaseOptions>()
            ?? new DatabaseOptions();

        services.Configure<DatabaseOptions>(configuration.GetSection(DatabaseOptions.SectionName));

        services.AddDbContext<LibravoxenDbContext>(options =>
        {
            if (databaseOptions.UsesSqlServer())
            {
                options.UseSqlServer(connectionString);
                options.ReplaceService<IMigrationsAssembly, SqlServerMigrationsAssembly>();
            }
            else
            {
                connectionString = SqliteConnectionStringExtensions.EnsureForeignKeysEnabled(connectionString);
                options.UseSqlite(connectionString);
                options.AddInterceptors(new SqliteForeignKeysConnectionInterceptor());
                options.ReplaceService<IMigrationsAssembly, SqliteMigrationsAssembly>();
            }
        });

        services.Configure<BootstrapAdminOptions>(configuration.GetSection(BootstrapAdminOptions.SectionName));

        services
            .AddIdentity<ApplicationUser, IdentityRole<Guid>>(options =>
            {
                options.User.RequireUniqueEmail = true;

                options.Password.RequiredLength = 12;
                options.Password.RequireDigit = true;
                options.Password.RequireLowercase = true;
                options.Password.RequireUppercase = true;
                options.Password.RequireNonAlphanumeric = true;

                options.Lockout.MaxFailedAccessAttempts = 5;
                options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
                options.Lockout.AllowedForNewUsers = true;
            })
            .AddEntityFrameworkStores<LibravoxenDbContext>()
            .AddDefaultTokenProviders();

        services.AddScoped<IBookRepository, BookRepository>();
        services.AddScoped<IMemberRepository, MemberRepository>();
        services.AddScoped<ILoanRepository, LoanRepository>();
        services.AddScoped<ILibravoxenTransactionCoordinator, EfCoreTransactionCoordinator>();
        services.AddSingleton<IReservationCreateGate, NoOpReservationCreateGate>();
        services.AddScoped<IReservationRepository, ReservationRepository>();
        services.AddScoped<IAuthorRepository, AuthorRepository>();
        services.AddScoped<IPublisherRepository, PublisherRepository>();
        services.AddScoped<ICategoryRepository, CategoryRepository>();
        services.AddScoped<IBookAuthorRepository, BookAuthorRepository>();
        services.AddScoped<IBookCategoryRepository, BookCategoryRepository>();
        services.AddScoped<ILanguageRepository, LanguageRepository>();

        services.AddScoped<IAuthenticationService, AuthenticationService>();
        services.AddScoped<ISystemAccountService, SystemAccountService>();
        services.AddScoped<IIdentityBootstrap, IdentityBootstrap>();

        return services;
    }
}