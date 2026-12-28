namespace Libravoxen.Infrastructure.Options;

public class DatabaseOptions
{
    public const string SectionName = "Database";

    public const string SqliteProvider = "Sqlite";

    public const string SqlServerProvider = "SqlServer";

    public string Provider { get; set; } = SqliteProvider;

    public bool UsesSqlServer() =>
        string.Equals(Provider, SqlServerProvider, StringComparison.OrdinalIgnoreCase);
}