using Libravoxen.Infrastructure.Database;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Libravoxen.Infrastructure.Persistence;

/// <summary>
/// Design-time factory for EF Core CLI (SQL Server migrations). Set
/// <see cref="DesignTimeConnectionEnvironmentVariable"/> before running EF tools.
/// </summary>
public class LibravoxenDbContextFactory : IDesignTimeDbContextFactory<LibravoxenDbContext>
{
    public const string DesignTimeConnectionEnvironmentVariable = "LIBRAVOXEN_EF_CONNECTION";

    public LibravoxenDbContext CreateDbContext(string[] args)
    {
        var connectionString = Environment.GetEnvironmentVariable(DesignTimeConnectionEnvironmentVariable);
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException(
                $"Set the {DesignTimeConnectionEnvironmentVariable} environment variable to a SQL Server " +
                $"connection string (for example Server=.;Database={LibravoxenDatabaseNames.DevelopmentSqlServerCatalog};" +
                "Trusted_Connection=True;TrustServerCertificate=True) before running EF Core tools.");
        }

        var optionsBuilder = new DbContextOptionsBuilder<LibravoxenDbContext>();
        var provider = Environment.GetEnvironmentVariable("LIBRAVOXEN_EF_PROVIDER");
        if (string.Equals(provider, "Sqlite", StringComparison.OrdinalIgnoreCase))
        {
            optionsBuilder.UseSqlite(connectionString.Trim());
            optionsBuilder.ReplaceService<IMigrationsAssembly, SqliteMigrationsAssembly>();
        }
        else
        {
            optionsBuilder.UseSqlServer(connectionString.Trim());
            optionsBuilder.ReplaceService<IMigrationsAssembly, SqlServerMigrationsAssembly>();
        }

        return new LibravoxenDbContext(optionsBuilder.Options);
    }
}