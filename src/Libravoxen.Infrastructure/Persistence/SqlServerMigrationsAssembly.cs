using System.Reflection;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Libravoxen.Infrastructure.Persistence;

internal sealed class SqlServerMigrationsAssembly : IMigrationsAssembly
{
    private readonly NamespacedMigrationsAssembly _inner = new("Libravoxen.Infrastructure.Migrations.SqlServer");

    public IReadOnlyDictionary<string, TypeInfo> Migrations => _inner.Migrations;

    public ModelSnapshot? ModelSnapshot => _inner.ModelSnapshot;

    public Assembly Assembly => _inner.Assembly;

    public string? FindMigrationId(TypeInfo migrationType) => _inner.FindMigrationId(migrationType);

    public string? FindMigrationId(string nameOrId) => _inner.FindMigrationId(nameOrId);

    public Migration CreateMigration(TypeInfo migrationType, string? activeProvider) =>
        _inner.CreateMigration(migrationType, activeProvider);
}