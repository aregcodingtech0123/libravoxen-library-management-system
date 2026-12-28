using System.Reflection;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Libravoxen.Infrastructure.Persistence;

/// <summary>
/// Limits EF Core to migrations in a single namespace (separate SQLite and SQL Server chains).
/// </summary>
internal sealed class NamespacedMigrationsAssembly : IMigrationsAssembly
{
    public NamespacedMigrationsAssembly(string migrationsNamespace)
    {
        Assembly = typeof(LibravoxenDbContext).Assembly;

        var migrationTypes = Assembly.DefinedTypes
            .Where(t => typeof(Migration).IsAssignableFrom(t) && !t.IsAbstract && t.Namespace == migrationsNamespace)
            .OrderBy(t => t.GetCustomAttribute<MigrationAttribute>()?.Id ?? t.Name, StringComparer.Ordinal)
            .ToList();

        var migrationDictionary = new Dictionary<string, TypeInfo>(StringComparer.Ordinal);
        foreach (var migrationType in migrationTypes)
        {
            var id = migrationType.GetCustomAttribute<MigrationAttribute>()?.Id
                ?? throw new InvalidOperationException($"Migration '{migrationType.Name}' is missing [Migration] attribute.");
            migrationDictionary[id] = migrationType;
        }

        Migrations = migrationDictionary;

        var snapshotType = Assembly.DefinedTypes
            .FirstOrDefault(t =>
                typeof(ModelSnapshot).IsAssignableFrom(t)
                && !t.IsAbstract
                && t.Namespace == migrationsNamespace);

        ModelSnapshot = snapshotType is null
            ? null
            : (ModelSnapshot?)Activator.CreateInstance(snapshotType.AsType());
    }

    public IReadOnlyDictionary<string, TypeInfo> Migrations { get; }

    public ModelSnapshot? ModelSnapshot { get; }

    public Assembly Assembly { get; }

    public string? FindMigrationId(TypeInfo migrationType) =>
        migrationType.GetCustomAttribute<MigrationAttribute>()?.Id;

    public string? FindMigrationId(string nameOrId)
    {
        if (Migrations.ContainsKey(nameOrId))
        {
            return nameOrId;
        }

        foreach (var (id, type) in Migrations)
        {
            if (string.Equals(type.Name, nameOrId, StringComparison.Ordinal))
            {
                return id;
            }
        }

        return null;
    }

    public Migration CreateMigration(TypeInfo migrationType, string? activeProvider)
    {
        var instance = (Migration)Activator.CreateInstance(migrationType.AsType())!;
        instance.ActiveProvider = activeProvider;
        return instance;
    }
}