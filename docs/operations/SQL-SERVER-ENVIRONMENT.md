# SQL Server environment readiness (Transition TM1)

**Status:** Controlled transition — SQL Server is being prepared as the future sole database provider.  
**Committed defaults today:** `Database:Provider` = `Sqlite` in `appsettings.json` (unchanged until **TM4**).  
**SQLite** remains in use for default local run, QA, and most integration tests until **TM2** and later milestones.

This document is the **TM1** setup guide: local development, integration-test prerequisites, database safety, and CI recommendations. It does not remove SQLite or change application code.

---

## 1. Strategic context

| Milestone | Scope |
|-----------|--------|
| **TM1** (this doc) | SQL Server environment documentation and safe setup scripts |
| **TM2** | Migrate integration tests from SQLite to SQL Server |
| **TM3** | Data and Identity preservation |
| **TM4** | Flip committed defaults and QA to SQL Server |
| **TM5+** | Remove SQLite packages and migration chain |
| **TM7** | In-repository CI workflow implementation |

**M10.2** implementation is **not** authorized by TM1.

---

## 2. SQL Server editions and installation

### 2.1 Option A — SQL Server Express (primary documented path)

**VERIFIED** in repository assumptions: integration tests and README use `Server=.\SQLEXPRESS` with Windows integrated authentication (`Trusted_Connection=True`).

| Topic | Guidance |
|-------|----------|
| **Use case** | Ordinary local development and running SQL Server integration tests |
| **Instance** | Default Express instance name is often `SQLEXPRESS` → connect with `.\SQLEXPRESS` |
| **Licensing** | Express is free with Microsoft license terms; suitable for dev/test — confirm current Microsoft documentation for your distribution |
| **Limits** | Express has resource limits (memory, CPU, database size) — sufficient for Libravoxen dev/test **INFERRED** |

**Install (Windows):** Download [SQL Server Express](https://www.microsoft.com/sql-server/sql-server-downloads) and install Database Engine. Enable **Mixed Mode** only if you plan SQL authentication; Libravoxen docs assume **Windows authentication**.

**Verify instance is running:**

```powershell
Get-Service -Name 'MSSQL$SQLEXPRESS' -ErrorAction SilentlyContinue | Select-Object Status, Name
sqlcmd -S ".\SQLEXPRESS" -E -Q "SELECT @@VERSION"
```

If `sqlcmd` is not on PATH, use **SQL Server Management Studio (SSMS)** or run from *SQL Server Command Prompt*.

### 2.2 Option B — SQL Server Developer Edition (optional)

| Topic | Guidance |
|-------|----------|
| **Use case** | Full SQL Server feature set on a dev machine (same engine as Enterprise, licensed for non-production dev/test) |
| **Licensing** | Developer Edition is free under Microsoft dev-test terms — **REQUIRES OWNER DECISION** to adopt as an officially supported team path |
| **Connection string** | **Do not** assume `.\SQLEXPRESS`. Use your instance name, e.g. `Server=localhost` or `Server=.\MSSQLSERVER`, or **LocalDB**: `Server=(localdb)\MSSQLLocalDB` — **REQUIRES RUNTIME VALIDATION** for your install |

After install, create catalogs **`LibravoxenDb`** and (optionally) **`LibravoxenQaDb`** using the same safety rules as Express (§4).

### 2.3 Option C — Docker SQL Server (optional / future CI)

| Topic | Guidance |
|-------|----------|
| **Use case** | Reproducible onboarding, Linux/macOS hosts, or CI agents without a native SQL Server install |
| **Mandatory?** | **No** for TM1 — Docker is **not** required to develop Libravoxen on Windows with Express |
| **Notes** | SQL Server Linux containers use SQL authentication (`SA` password) by default; connection strings differ from integrated auth — use secrets, never commit passwords |
| **TM7** | Service-container CI may use Docker — see §7 |

**REQUIRES OWNER DECISION:** Whether the team standardizes on Docker for CI or optional dev.

---

## 3. Connection configuration

### 3.1 Configuration sources (read order)

**VERIFIED** in `src/Libravoxen.Api`:

| Source | Role |
|--------|------|
| `appsettings.json` | Default `Database:Provider` = `Sqlite`, SQLite file connection |
| `appsettings.Development.json` | Logging overrides only |
| `appsettings.QA.json` | `Provider` = `Sqlite`; QA path injected in `Program.cs` for environment `QA` |
| **User Secrets** (`UserSecretsId` on `Libravoxen.Api`) | Local override for SQL Server cutover — **not committed** |
| Environment variables | Standard .NET configuration (e.g. `ConnectionStrings__DefaultConnection`) |

**TM4** will change committed defaults. **TM1 does not.**

### 3.2 SQL Server development (optional cutover via User Secrets)

Use **placeholders** — replace server name if not using Express:

```powershell
dotnet user-secrets init --project src/Libravoxen.Api

dotnet user-secrets set "Database:Provider" "SqlServer" --project src/Libravoxen.Api

dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Server=.\SQLEXPRESS;Database=LibravoxenDb;Trusted_Connection=True;TrustServerCertificate=True" --project src/Libravoxen.Api
```

| Key | Intended value |
|-----|----------------|
| `Database:Provider` | `SqlServer` (constant `DatabaseOptions.SqlServerProvider` in code) |
| `ConnectionStrings:DefaultConnection` | Must resolve to catalog **`LibravoxenDb`** for Development |

**Guards:** `DatabaseConnectionGuard.EnsureDevelopmentConnectionIsolated` rejects Development SQL Server if catalog is not **`LibravoxenDb`** or if it is **`LibravoxenQaDb`**.

### 3.3 SQL Server QA (future TM4)

Constants in `LibravoxenDatabaseNames`:

| Catalog | Purpose |
|---------|---------|
| `LibravoxenDb` | Development SQL Server only |
| `LibravoxenQaDb` | QA SQL Server (guards exist; committed QA still uses SQLite file today) |

**TM1:** QA remains SQLite (`libravoxen.qa.db` under `%LOCALAPPDATA%`). Do not point QA tools at `LibravoxenDb`.

### 3.4 Design-time EF Core (`LibravoxenDbContextFactory`)

**VERIFIED:** Set `LIBRAVOXEN_EF_CONNECTION` to a SQL Server connection string before `dotnet ef` commands. Default factory provider is **SqlServer** unless `LIBRAVOXEN_EF_PROVIDER=Sqlite`.

```powershell
$env:LIBRAVOXEN_EF_CONNECTION = "Server=.\SQLEXPRESS;Database=LibravoxenDb;Trusted_Connection=True;TrustServerCertificate=True"

dotnet ef migrations list --project src/Libravoxen.Infrastructure --startup-project src/Libravoxen.Api --connection $env:LIBRAVOXEN_EF_CONNECTION
```

SQLite migration authoring (dual chain) still uses `LIBRAVOXEN_EF_PROVIDER=Sqlite` per README — until SQLite retirement.

---

## 4. Database creation, migration, and bootstrap

Three separate steps — **do not confuse them.**

| Step | Who | What |
|------|-----|------|
| **1. Create empty database** | DBA/developer | `CREATE DATABASE` for `[LibravoxenDb]` (and later `[LibravoxenQaDb]`) — see script §4.1 |
| **2. EF Core migrate** | Application or CLI | Applies `Migrations/SqlServer/*` to create schema, triggers, seed data |
| **3. Identity bootstrap** | Application startup | `Program.cs` runs `Migrate()` then `IIdentityBootstrap.InitializeAsync()` — roles + bootstrap admin if no active admin |

**VERIFIED:** Startup in `Program.cs` calls `db.Database.Migrate()` and identity bootstrap automatically in Development, QA, and IntegrationTests environments.

### 4.1 Safe creation script (no drop, allowed names only)

Repository script (review before use):

`scripts/sqlserver/Create-LibravoxenDatabase.sql`

Parameters:

- **`@TargetCatalog`** must be exactly `LibravoxenDb` or `LibravoxenQaDb`.
- Creates the database **only if it does not exist**.
- **Never** drops or overwrites data.

Example (Express, integrated auth):

```powershell
sqlcmd -S ".\SQLEXPRESS" -E -i "scripts/sqlserver/Create-LibravoxenDatabase.sql" -v TargetCatalog="LibravoxenDb"
```

One-liner (equivalent, from README):

```powershell
sqlcmd -S ".\SQLEXPRESS" -E -Q "IF DB_ID('LibravoxenDb') IS NULL CREATE DATABASE [LibravoxenDb];"
```

**TM1:** Run scripts manually when you choose — documentation does not execute them for you.

### 4.2 Identity transfer (optional, TM3 scope)

Copying Identity from SQLite to SQL Server uses `tools/DevelopmentIdentityTransfer` into **empty** Identity tables on `LibravoxenDb`. That is **not** part of TM1 execution.

---

## 5. Running the application on SQL Server

1. Install and verify SQL Server (§2).  
2. Create `LibravoxenDb` (§4.1).  
3. Configure User Secrets (§3.2).  
4. Configure bootstrap admin secrets (see README *Authentication and Authorization*).  
5. Run:

   ```powershell
   dotnet run --project src/Libravoxen.Api --launch-profile http
   ```

6. Verify: `GET http://localhost:5252/health/live` and `/health/ready` → 200.

Without User Secrets, the API still uses **SQLite** (`libravoxen.db` under the API content root).

### 5.1 Common failures

| Symptom | Likely cause |
|---------|----------------|
| Startup refused: database must be `LibravoxenDb` | Connection string catalog wrong for Development SQL Server |
| Startup refused: QA database path | Development pointing at QA SQLite path — check secrets |
| Cannot open database / login failed | SQL Server not running, wrong instance name, or Windows account lacks login |
| Bootstrap admin error | No active admin and missing `BootstrapAdmin:*` secrets |
| A network-related or instance-specific error | Try `.\SQLEXPRESS` instead of `.` or verify instance name |

---

## 6. SQL Server integration tests (prerequisites only — TM2 migrates tests)

**VERIFIED** infrastructure:

| Component | Location |
|-----------|----------|
| `SqlServerWebApplicationFactory` | `tests/Libravoxen.IntegrationTests/Infrastructure/` |
| `SqlServerTestDatabase` | Master `.\SQLEXPRESS`, creates `LibravoxenIntegrationTests_{guid}` |
| `SqlServerConcurrentCheckoutWebApplicationFactory` | Extends SQL Server factory |
| Environment name | `IntegrationTests` (`LibravoxenIntegrationTestEnvironment.Name`) |
| Guard | `DatabaseConnectionGuard.EnsureIntegrationTestSqlServerCatalog` |

### 6.1 Prerequisites

1. **SQL Server reachable** at `Server=.\SQLEXPRESS` (or change **only in local dev** after forking test connection constants — **not** done in TM1).  
2. **Windows authentication** with permission to `CREATE DATABASE` on the instance (test harness creates/drops disposable DBs).  
3. **`SqlServerTestDatabase.EnsureSqlServerAvailableOrThrow()`** — tests using `SqlServerWebApplicationFactory` throw a clear error if Express is down.

### 6.2 Disposable database naming and safety

| Rule | Detail |
|------|--------|
| Prefix | `LibravoxenIntegrationTests_` + GUID |
| **Forbidden** | `LibravoxenDb`, `LibravoxenQaDb` — startup **refuses** protected catalogs |
| Lifecycle | Created in `SqlServerWebApplicationFactory.InitializeAsync`, dropped in `DisposeAsync` |
| Parallel runs | Each fixture gets a unique database name — parallel test collections reduce contention **INFERRED** |

### 6.3 Running integration tests (TM2)

**VERIFIED (TM2):** `LibravoxenWebApplicationFactory` provisions an isolated SQL Server database per fixture (`LibravoxenIntegrationTests_{guid}`). Integration tests require a reachable **`.\SQLEXPRESS`** instance (see `SqlServerTestDatabase`).

```powershell
dotnet test Libravoxen.slnx --project tests/Libravoxen.IntegrationTests
```

If SQL Server is unavailable, fixture initialization throws from `EnsureSqlServerAvailableOrThrow()` — tests **fail explicitly**, they do not silently skip.

**Policy (recommended):**

| Context | If SQL Server unavailable |
|---------|---------------------------|
| **CI (future TM7)** | **Fail the job** — do not report success with skipped integration tests |
| **Local developer** | Install/start SQL Server Express or run unit tests only (`Libravoxen.UnitTests`) |

### 6.4 Application defaults (unchanged until TM4)

Committed **`appsettings.json`** still defaults to **SQLite** for running the API. Only the **integration test host** uses SQL Server after TM2.

SQLite packages, migrations, and production DI branches remain until a later approved milestone.

---

## 7. CI architecture recommendation (documentation only — TM7 implements)

No in-repository CI workflow exists today (**VERIFIED**).

### 7.1 Options compared

| Criterion | Service container (e.g. `mssql-server` image) | Self-hosted / VM SQL Server |
|-----------|-----------------------------------------------|-----------------------------|
| OS | Linux/macOS/Windows agents | Often Windows |
| Startup | Image pull + container start (tens of seconds) | Usually always-on |
| Auth | SQL login (`SA` or app user) — secrets required | Integrated or SQL auth |
| CREATE DATABASE | Grant test user `dbcreator` or pre-provision | Same |
| Maintenance | Image updates, password rotation | Patch SQL Server |
| Cost | GitHub/hosted minutes + registry | Machine cost |

### 7.2 Recommendation

**Primary recommendation for future TM7:** **SQL Server service container** on Linux-hosted CI with:

- `SA_PASSWORD` / `MSSQL_SA_PASSWORD` from CI secrets (never in repo).  
- Connection string using SQL auth and a disposable catalog prefix matching `LibravoxenIntegrationTests_`.  
- **May require** a small TM2/TM7 code change to make `SqlServerTestDatabase.MasterConnectionString` configurable via environment variable — **not in TM1**.

**Alternative:** Self-hosted Windows runner with SQL Express for teams already on that model.

### 7.3 CI policy (required)

| Rule | Rationale |
|------|-----------|
| Integration tests that require SQL Server **must fail** the pipeline if SQL Server is unavailable | Prevents silent loss of coverage |
| Do not use default `true` skip traits for required suites in CI | TM2/TM7 should gate **required** jobs |
| Optional local-only skip | Documented explicitly; never in merge gate |

**REQUIRES OWNER DECISION:** CI provider (GitHub Actions, Azure Pipelines, etc.) and container vs self-hosted.

---

## 8. Environment cheat sheet

| Environment | `ASPNETCORE_ENVIRONMENT` | Provider (today) | Data store |
|-------------|--------------------------|------------------|------------|
| Development (default) | `Development` | Sqlite unless User Secrets | `src/Libravoxen.Api/libravoxen.db` |
| Development (SQL cutover) | `Development` | SqlServer via secrets | `LibravoxenDb` |
| QA | `QA` | Sqlite | `%LOCALAPPDATA%\Libravoxen\QA\libravoxen.qa.db` |
| Integration tests | `IntegrationTests` | Mostly Sqlite; SqlServer factories for SQL suites | Temp `.db` or `LibravoxenIntegrationTests_*` |

---

## 9. TM1 acceptance checklist

| Criterion | Status |
|-----------|--------|
| Clear SQL Server setup guide | This document |
| Safe connection configuration documented | §3 |
| Dev/QA catalog boundaries documented | §3.3, §8 |
| Integration-test prerequisites documented | §6 |
| CI strategy + no-silent-skip policy | §7 |
| No secrets committed | **REQUIRES VERIFICATION** after edits (§10) |
| No SQLite removal | **VERIFIED** — code untouched in TM1 |
| Committed default still Sqlite | **VERIFIED** — TM4 |

**Pending:** **REQUIRES RUNTIME VALIDATION** — new developer walkthrough on clean VM; **REQUIRES OWNER DECISION** — Developer Edition and CI hosting.

---

## 10. References (source)

| Topic | File |
|-------|------|
| Provider selection | `src/Libravoxen.Infrastructure/DependencyInjection.cs` |
| Database options | `src/Libravoxen.Infrastructure/Options/DatabaseOptions.cs` |
| Catalog names | `src/Libravoxen.Infrastructure/Database/LibravoxenDatabaseNames.cs` |
| Connection guards | `src/Libravoxen.Infrastructure/Database/DatabaseConnectionGuard.cs` |
| Startup migrate/bootstrap | `src/Libravoxen.Api/Program.cs` |
| Test database helper | `tests/Libravoxen.IntegrationTests/Infrastructure/SqlServerTestDatabase.cs` |
| SQL Server migrations | `src/Libravoxen.Infrastructure/Migrations/SqlServer/` |