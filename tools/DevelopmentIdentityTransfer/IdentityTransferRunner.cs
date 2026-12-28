using Microsoft.Data.SqlClient;
using Microsoft.Data.Sqlite;

namespace Libravoxen.DevelopmentIdentityTransfer;

internal static class IdentityTransferRunner
{
    public static async Task<TransferReport> RunAsync(string sqlitePath, string sqlServerConnection)
    {
        var sqliteCs = new SqliteConnectionStringBuilder { DataSource = sqlitePath, Mode = SqliteOpenMode.ReadOnly }
            .ConnectionString;

        await using var sqlite = new SqliteConnection(sqliteCs);
        await sqlite.OpenAsync();

        await using var sql = new SqlConnection(sqlServerConnection);
        await sql.OpenAsync();

        await EnsureTargetIdentityEmptyAsync(sql);

        foreach (var table in IdentityTables.All)
        {
            var count = await SqliteScalarIntAsync(sqlite, $"SELECT COUNT(*) FROM [{table}]");
            Console.WriteLine($"{table} source rows: {count}");
        }

        await using var tx = (SqlTransaction)await sql.BeginTransactionAsync();
        try
        {
            await CopyTableAsync(sqlite, sql, tx, "AspNetRoles", identityInsert: false);
            await CopyTableAsync(sqlite, sql, tx, "AspNetUsers", identityInsert: false);
            await CopyTableAsync(sqlite, sql, tx, "AspNetRoleClaims", identityInsert: true);
            await CopyTableAsync(sqlite, sql, tx, "AspNetUserClaims", identityInsert: true);
            await CopyTableAsync(sqlite, sql, tx, "AspNetUserLogins", identityInsert: false);
            await CopyTableAsync(sqlite, sql, tx, "AspNetUserRoles", identityInsert: false);
            await CopyTableAsync(sqlite, sql, tx, "AspNetUserTokens", identityInsert: false);
            await tx.CommitAsync();
        }
        catch
        {
            await tx.RollbackAsync();
            throw;
        }

        return await VerifyAsync(sqlite, sql);
    }

    private static async Task EnsureTargetIdentityEmptyAsync(SqlConnection sql)
    {
        foreach (var table in IdentityTables.AllReverseDependencyOrder)
        {
            var count = await SqlServerScalarIntAsync(sql, $"SELECT COUNT(*) FROM [{table}]");
            if (count > 0)
            {
                throw new InvalidOperationException(
                    $"Target table '{table}' already contains {count} row(s). Import aborted.");
            }
        }
    }

    private static async Task CopyTableAsync(
        SqliteConnection sqlite,
        SqlConnection sql,
        SqlTransaction tx,
        string table,
        bool identityInsert)
    {
        var columns = await GetSqliteColumnNamesAsync(sqlite, table);
        if (columns.Count == 0)
        {
            return;
        }

        var columnList = string.Join(", ", columns.Select(c => $"[{c}]"));
        await using var select = sqlite.CreateCommand();
        select.CommandText = $"SELECT {columnList} FROM [{table}]";
        await using var reader = await select.ExecuteReaderAsync();
        if (!reader.HasRows)
        {
            return;
        }

        if (identityInsert)
        {
            await SqlServerExecuteAsync(sql, tx, $"SET IDENTITY_INSERT [{table}] ON");
        }

        var parameters = columns.Select((_, i) => $"@p{i}").ToArray();
        var insertSql = $"INSERT INTO [{table}] ({columnList}) VALUES ({string.Join(", ", parameters)})";
        while (await reader.ReadAsync())
        {
            await using var insert = sql.CreateCommand();
            insert.Transaction = tx;
            insert.CommandText = insertSql;
            for (var i = 0; i < columns.Count; i++)
            {
                insert.Parameters.AddWithValue($"@p{i}", reader.IsDBNull(i) ? DBNull.Value : reader.GetValue(i));
            }

            await insert.ExecuteNonQueryAsync();
        }

        if (identityInsert)
        {
            await SqlServerExecuteAsync(sql, tx, $"SET IDENTITY_INSERT [{table}] OFF");
        }
    }

    private static async Task<TransferReport> VerifyAsync(SqliteConnection sqlite, SqlConnection sql)
    {
        var report = new TransferReport { Success = true };

        report.UserGuidEquality = await GuidSetsEqualAsync(
            await SqliteReadGuidSetAsync(sqlite, "AspNetUsers", "Id"),
            await SqlServerReadGuidSetAsync(sql, "AspNetUsers", "Id"));
        report.RoleGuidEquality = await GuidSetsEqualAsync(
            await SqliteReadGuidSetAsync(sqlite, "AspNetRoles", "Id"),
            await SqlServerReadGuidSetAsync(sql, "AspNetRoles", "Id"));
        report.UserRoleEquality = (await SqliteReadUserRolePairsAsync(sqlite))
            .SetEquals(await SqlServerReadUserRolePairsAsync(sql));

        report.PasswordHashEquality = await UserColumnEqualByIdAsync(sqlite, sql, "PasswordHash");
        report.SecurityStampEquality = await UserColumnEqualByIdAsync(sqlite, sql, "SecurityStamp");
        report.ConcurrencyStampEquality = await UserColumnEqualByIdAsync(sqlite, sql, "ConcurrencyStamp");
        report.NormalizedUserNameEquality = await UserColumnEqualByIdAsync(sqlite, sql, "NormalizedUserName");
        report.NormalizedEmailEquality = await UserColumnEqualByIdAsync(sqlite, sql, "NormalizedEmail");

        foreach (var table in IdentityTables.All)
        {
            var source = await SqliteScalarIntAsync(sqlite, $"SELECT COUNT(*) FROM [{table}]");
            var target = await SqlServerScalarIntAsync(sql, $"SELECT COUNT(*) FROM [{table}]");
            var match = source == target;
            report.RowCountMatch[table] = match;
            if (!match)
            {
                report.Success = false;
            }
        }

        if (!report.UserGuidEquality || !report.RoleGuidEquality || !report.UserRoleEquality
            || !report.PasswordHashEquality || !report.SecurityStampEquality || !report.ConcurrencyStampEquality
            || !report.NormalizedUserNameEquality || !report.NormalizedEmailEquality)
        {
            report.Success = false;
        }

        return report;
    }

    private static Task<bool> GuidSetsEqualAsync(HashSet<Guid> left, HashSet<Guid> right) =>
        Task.FromResult(left.SetEquals(right));

    private static async Task<bool> UserColumnEqualByIdAsync(
        SqliteConnection sqlite,
        SqlConnection sql,
        string column)
    {
        var source = await SqliteReadUserColumnByIdAsync(sqlite, column);
        var target = await SqlServerReadUserColumnByIdAsync(sql, column);
        if (source.Count != target.Count)
        {
            return false;
        }

        foreach (var (userId, value) in source)
        {
            if (!target.TryGetValue(userId, out var other) || !string.Equals(value, other, StringComparison.Ordinal))
            {
                return false;
            }
        }

        return true;
    }

    private static async Task<Dictionary<Guid, string>> SqliteReadUserColumnByIdAsync(
        SqliteConnection sqlite,
        string column)
    {
        var map = new Dictionary<Guid, string>();
        await using var cmd = sqlite.CreateCommand();
        cmd.CommandText = $"SELECT Id, [{column}] FROM AspNetUsers";
        await using var reader = await cmd.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            map[Guid.Parse(reader.GetString(0))] = reader.IsDBNull(1) ? string.Empty : reader.GetString(1);
        }

        return map;
    }

    private static async Task<Dictionary<Guid, string>> SqlServerReadUserColumnByIdAsync(
        SqlConnection sql,
        string column)
    {
        var map = new Dictionary<Guid, string>();
        await using var cmd = sql.CreateCommand();
        cmd.CommandText = $"SELECT Id, [{column}] FROM AspNetUsers";
        await using var reader = await cmd.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            map[reader.GetGuid(0)] = reader.IsDBNull(1) ? string.Empty : reader.GetString(1);
        }

        return map;
    }

    private static async Task<List<string>> GetSqliteColumnNamesAsync(SqliteConnection sqlite, string table)
    {
        var columns = new List<string>();
        await using var cmd = sqlite.CreateCommand();
        cmd.CommandText = $"PRAGMA table_info([{table}])";
        await using var reader = await cmd.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            columns.Add(reader.GetString(1));
        }

        return columns;
    }

    private static async Task<HashSet<Guid>> SqliteReadGuidSetAsync(SqliteConnection sqlite, string table, string column)
    {
        var set = new HashSet<Guid>();
        await using var cmd = sqlite.CreateCommand();
        cmd.CommandText = $"SELECT [{column}] FROM [{table}]";
        await using var reader = await cmd.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            set.Add(Guid.Parse(reader.GetString(0)));
        }

        return set;
    }

    private static async Task<HashSet<Guid>> SqlServerReadGuidSetAsync(SqlConnection sql, string table, string column)
    {
        var set = new HashSet<Guid>();
        await using var cmd = sql.CreateCommand();
        cmd.CommandText = $"SELECT [{column}] FROM [{table}]";
        await using var reader = await cmd.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            set.Add(reader.GetGuid(0));
        }

        return set;
    }

    private static async Task<HashSet<(Guid UserId, Guid RoleId)>> SqliteReadUserRolePairsAsync(SqliteConnection sqlite)
    {
        var set = new HashSet<(Guid, Guid)>();
        await using var cmd = sqlite.CreateCommand();
        cmd.CommandText = "SELECT UserId, RoleId FROM AspNetUserRoles";
        await using var reader = await cmd.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            set.Add((Guid.Parse(reader.GetString(0)), Guid.Parse(reader.GetString(1))));
        }

        return set;
    }

    private static async Task<HashSet<(Guid UserId, Guid RoleId)>> SqlServerReadUserRolePairsAsync(SqlConnection sql)
    {
        var set = new HashSet<(Guid, Guid)>();
        await using var cmd = sql.CreateCommand();
        cmd.CommandText = "SELECT UserId, RoleId FROM AspNetUserRoles";
        await using var reader = await cmd.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            set.Add((reader.GetGuid(0), reader.GetGuid(1)));
        }

        return set;
    }

    private static async Task<List<string>> SqliteReadOrderedStringsAsync(
        SqliteConnection sqlite,
        string table,
        string column,
        string orderBy)
    {
        var values = new List<string>();
        await using var cmd = sqlite.CreateCommand();
        cmd.CommandText = $"SELECT [{column}] FROM [{table}] ORDER BY [{orderBy}]";
        await using var reader = await cmd.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            values.Add(reader.IsDBNull(0) ? string.Empty : reader.GetString(0));
        }

        return values;
    }

    private static async Task<List<string>> SqlServerReadOrderedStringsAsync(
        SqlConnection sql,
        string table,
        string column,
        string orderBy)
    {
        var values = new List<string>();
        await using var cmd = sql.CreateCommand();
        cmd.CommandText = $"SELECT [{column}] FROM [{table}] ORDER BY [{orderBy}]";
        await using var reader = await cmd.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            values.Add(reader.IsDBNull(0) ? string.Empty : reader.GetString(0));
        }

        return values;
    }

    private static async Task<int> SqliteScalarIntAsync(SqliteConnection sqlite, string sqlText)
    {
        await using var cmd = sqlite.CreateCommand();
        cmd.CommandText = sqlText;
        return Convert.ToInt32(await cmd.ExecuteScalarAsync());
    }

    private static async Task<int> SqlServerScalarIntAsync(SqlConnection sql, string sqlText)
    {
        await using var cmd = sql.CreateCommand();
        cmd.CommandText = sqlText;
        return Convert.ToInt32(await cmd.ExecuteScalarAsync());
    }

    private static async Task SqlServerExecuteAsync(SqlConnection sql, SqlTransaction tx, string sqlText)
    {
        await using var cmd = sql.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = sqlText;
        await cmd.ExecuteNonQueryAsync();
    }
}

internal static class IdentityTables
{
    public static readonly string[] All =
    [
        "AspNetRoles", "AspNetUsers", "AspNetRoleClaims", "AspNetUserClaims",
        "AspNetUserLogins", "AspNetUserRoles", "AspNetUserTokens"
    ];

    public static readonly string[] AllReverseDependencyOrder =
    [
        "AspNetUserTokens", "AspNetUserLogins", "AspNetUserClaims", "AspNetRoleClaims",
        "AspNetUserRoles", "AspNetUsers", "AspNetRoles"
    ];
}

internal sealed class TransferReport
{
    public bool Success { get; set; }
    public bool UserGuidEquality { get; set; }
    public bool RoleGuidEquality { get; set; }
    public bool UserRoleEquality { get; set; }
    public bool PasswordHashEquality { get; set; }
    public bool SecurityStampEquality { get; set; }
    public bool ConcurrencyStampEquality { get; set; }
    public bool NormalizedUserNameEquality { get; set; }
    public bool NormalizedEmailEquality { get; set; }
    public Dictionary<string, bool> RowCountMatch { get; } = new(StringComparer.Ordinal);
}