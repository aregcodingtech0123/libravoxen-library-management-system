using Libravoxen.Infrastructure.Database;
using Microsoft.Data.SqlClient;

namespace Libravoxen.IntegrationTests.Infrastructure;

public static class SqlServerTestDatabase
{
    public static string MasterConnectionString { get; } =
        "Server=.\\SQLEXPRESS;Database=master;Trusted_Connection=True;TrustServerCertificate=True";

    public static string CreateConnectionString(string databaseName) =>
        $"Server=.\\SQLEXPRESS;Database={databaseName};Trusted_Connection=True;TrustServerCertificate=True";

    public static void EnsureAllowedTestDatabaseName(string connectionString) =>
        DatabaseConnectionGuard.EnsureIntegrationTestSqlServerCatalog(connectionString);

    public static bool IsSqlServerAvailable()
    {
        try
        {
            using var conn = new SqlConnection(MasterConnectionString);
            conn.Open();
            return true;
        }
        catch (SqlException)
        {
            return false;
        }
        catch (InvalidOperationException)
        {
            return false;
        }
    }

    public static void EnsureSqlServerAvailableOrThrow()
    {
        if (!IsSqlServerAvailable())
        {
            throw new InvalidOperationException(
                "SQL Server integration tests require a reachable .\\SQLEXPRESS instance.");
        }
    }

    public static async Task EnsureDatabaseExistsAsync(string databaseName)
    {
        await using var conn = new SqlConnection(MasterConnectionString);
        await conn.OpenAsync();
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = $"""
            IF DB_ID(@db) IS NULL
            BEGIN
                EXEC('CREATE DATABASE [' + @db + ']');
            END
            """;
        cmd.Parameters.AddWithValue("@db", databaseName);
        await cmd.ExecuteNonQueryAsync();
    }

    public static async Task DropDatabaseAsync(string databaseName)
    {
        await using var conn = new SqlConnection(MasterConnectionString);
        await conn.OpenAsync();
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = $"""
            IF DB_ID(@db) IS NOT NULL
            BEGIN
                ALTER DATABASE [{databaseName}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE;
                DROP DATABASE [{databaseName}];
            END
            """;
        cmd.Parameters.AddWithValue("@db", databaseName);
        try
        {
            await cmd.ExecuteNonQueryAsync();
        }
        catch (SqlException)
        {
            // Best-effort test cleanup.
        }
    }
}