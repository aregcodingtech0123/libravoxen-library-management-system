using Libravoxen.DevelopmentIdentityTransfer;
using Microsoft.Data.SqlClient;

const string DefaultSqliteRelativePath = "src/Libravoxen.Api/libravoxen.db";
const string DefaultSqlServer =
    "Server=.\\SQLEXPRESS;Database=LibravoxenDb;Trusted_Connection=True;TrustServerCertificate=True";

var repoRoot = ResolveRepoRoot();
var sqlitePath = ResolveSqlitePath(args, repoRoot);
var sqlServerConnection = Environment.GetEnvironmentVariable("LIBRAVOXEN_DEV_SQLSERVER")
    ?? DefaultSqlServer;

EnsureTargetIsDevelopmentDatabase(sqlServerConnection);

Console.WriteLine($"SQLite source: {sqlitePath}");
Console.WriteLine("SQL Server target: LibravoxenDb (connection details omitted).");

var report = await IdentityTransferRunner.RunAsync(sqlitePath, sqlServerConnection);
PrintVerification(report);
Environment.Exit(report.Success ? 0 : 1);

static string ResolveRepoRoot()
{
    var dir = new DirectoryInfo(AppContext.BaseDirectory);
    for (var i = 0; i < 8 && dir is not null; i++, dir = dir.Parent)
    {
        if (File.Exists(Path.Combine(dir.FullName, "Libravoxen.slnx")))
        {
            return dir.FullName;
        }
    }

    throw new InvalidOperationException("Could not locate repository root.");
}

static string ResolveSqlitePath(string[] args, string repoRoot)
{
    var fromArg = args.FirstOrDefault(a => a.StartsWith("--sqlite=", StringComparison.OrdinalIgnoreCase));
    if (fromArg is not null)
    {
        return Path.GetFullPath(fromArg["--sqlite=".Length..], repoRoot);
    }

    return Path.GetFullPath(Path.Combine(repoRoot, DefaultSqliteRelativePath));
}

static void EnsureTargetIsDevelopmentDatabase(string connectionString)
{
    var builder = new SqlConnectionStringBuilder(connectionString);
    if (!string.Equals(builder.InitialCatalog, "LibravoxenDb", StringComparison.OrdinalIgnoreCase))
    {
        throw new InvalidOperationException(
            $"Refusing to import into '{builder.InitialCatalog}'. Only LibravoxenDb is allowed.");
    }
}

static void PrintVerification(TransferReport report)
{
    Console.WriteLine("Verification:");
    Console.WriteLine($"  User GUID equality: {(report.UserGuidEquality ? "PASS" : "FAIL")}");
    Console.WriteLine($"  Role GUID equality: {(report.RoleGuidEquality ? "PASS" : "FAIL")}");
    Console.WriteLine($"  User-role equality: {(report.UserRoleEquality ? "PASS" : "FAIL")}");
    Console.WriteLine($"  PasswordHash equality: {(report.PasswordHashEquality ? "PASS" : "FAIL")}");
    Console.WriteLine($"  SecurityStamp equality: {(report.SecurityStampEquality ? "PASS" : "FAIL")}");
    Console.WriteLine($"  ConcurrencyStamp equality: {(report.ConcurrencyStampEquality ? "PASS" : "FAIL")}");
    Console.WriteLine($"  NormalizedUserName equality: {(report.NormalizedUserNameEquality ? "PASS" : "FAIL")}");
    Console.WriteLine($"  NormalizedEmail equality: {(report.NormalizedEmailEquality ? "PASS" : "FAIL")}");
    foreach (var (table, ok) in report.RowCountMatch)
    {
        Console.WriteLine($"  {table} row counts: {(ok ? "PASS" : "FAIL")}");
    }
}