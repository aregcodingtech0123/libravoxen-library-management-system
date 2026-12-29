# SQL Server environment readiness and transition

**Status:** **TM4 FULLY COMPLETE** — SQL Server is the Development and integration-test provider. **SQLite** remains for QA, root `appsettings.json` fallback, and dual migration chains until a separately approved retirement milestone.

**Completed milestones:** TM1 (this guide and scripts), **TM2** (integration tests on SQL Server), **TM3** (Development Identity preservation on `LibravoxenDb`), **TM4** (Development SQL Server cutover and live HTTP Identity verification).

**TM4.2:** Development uses **SqlServer** with `LibravoxenDb`; committed `appsettings.Development.json` sets the provider; connection strings remain in User Secrets or environment variables.

**TM4.3.1:** Owner-run live HTTP verification against Development `LibravoxenDb` **passed** (exit code 0). See §11.

**Not approved:** Migrating QA to SQL Server (`LibravoxenQaDb`), removing SQLite packages/migrations, or dropping retained SQLite files. TM4 does **not** include M10, production deployment, or SQLite retirement.

This document covers local SQL Server setup, database safety, Development/QA boundaries, integration tests, and CI recommendations.

---

## 1. Strategic context

| Milestone | Scope |
|-----------|--------|
| **TM1** | SQL Server environment documentation and safe setup scripts |
| **TM2** | Migrate integration tests from SQLite to SQL Server — **complete** |
| **TM3** | Data and Identity preservation on `LibravoxenDb` |
| **TM4** | Development SQL Server cutover + live HTTP Identity verification — **fully complete** |
| **Future** | Optional QA SQL Server migration — **separate owner approval** (QA stays SQLite today) |
| **TM5+** | Remove SQLite packages and migration chain — **not authorized** |
| **TM7** | In-repository CI workflow implementation |

---

## 2. SQL Server editions and installation

### 2.1 Option A — SQL Server Express (primary documented path)

Repository assumptions: integration tests and local Development use `Server=.\SQLEXPRESS` with Windows integrated authentication (`Trusted_Connection=True`) where documented.

| Topic | Guidance |
|-------|----------|
| **Use case** | Ordinary local development and running SQL Server integration tests |
| **Instance** | Default Express instance name is often `SQLEXPRESS` → connect with `.\SQLEXPRESS` |
| **Licensing** | Express is free with Microsoft license terms; suitable for dev/test — confirm current Microsoft documentation for your distribution |
| **Limits** | Express has resource limits (memory, CPU, database size) — sufficient for Libravoxen dev/test in practice |

**Install (Windows):** Download [SQL Server Express](https://www.microsoft.com/sql-server/sql-server-downloads) and install Database Engine. Enable **Mixed Mode** only if you plan SQL authentication; Libravoxen docs assume **Windows authentication** for local Express.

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
| **Licensing** | Developer Edition is free under Microsoft dev-test terms — **requires owner decision** to adopt as an officially supported team path |
| **Connection string** | **Do not** assume `.\SQLEXPRESS`. Use your instance name, e.g. `Server=localhost` or `Server=.\MSSQLSERVER`, or **LocalDB**: `Server=(localdb)\MSSQLLocalDB` — validate on your install |

After install, create catalog **`LibravoxenDb`** using the same safety rules as Express (§4). Do not create **`LibravoxenQaDb`** unless a future QA SQL Server migration is approved.

### 2.3 Option C — Docker SQL Server (optional / future CI)

| Topic | Guidance |
|-------|----------|
| **Use case** | Reproducible onboarding, Linux/macOS hosts, or CI agents without a native SQL Server install |
| **Mandatory?** | **No** for local Windows development with Express |
| **Notes** | SQL Server Linux containers use SQL authentication (`SA` password) by default; connection strings differ from integrated auth — use secrets, never commit passwords |
| **TM7** | Service-container CI may use Docker — see §7 |

**Requires owner decision:** Whether the team standardizes on Docker for CI or optional dev.

---

## 3. Connection configuration

### 3.1 Configuration sources (read order)

**In `src/Libravoxen.Api`:**

| Source | Role |
|--------|------|
| `appsettings.json` | Default `Database:Provider` = `Sqlite`, SQLite file connection (fallback / non-Development) |
| `appsettings.Development.json` | `Database:Provider` = **SqlServer** (Development normal provider) |
| `appsettings.QA.json` | `Provider` = `Sqlite`; QA path injected in `Program.cs` for environment `QA` |
| **User Secrets** (`UserSecretsId` on `Libravoxen.Api`) | Local **connection string** for Development SQL Server — **not committed** |
| Environment variables | Standard .NET configuration (e.g. `ConnectionStrings__DefaultConnection`, `Database__Provider`) |

### 3.2 SQL Server development (connection string)

Committed Development settings select **SqlServer**. Configure the connection string locally — **do not commit** server names with secrets or SQL passwords.

```powershell
dotnet user-secrets init --project src/Libravoxen.Api

dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Server=.\SQLEXPRESS;Database=LibravoxenDb;Trusted_Connection=True;TrustServerCertificate=True" --project src/Libravoxen.Api
```

| Key | Intended value |
|-----|----------------|
| `Database:Provider` | **SqlServer** in `appsettings.Development.json` (override via secrets/env only if needed) |
| `ConnectionStrings:DefaultConnection` | Must resolve to catalog **`LibravoxenDb`** for Development SQL Server |

**Guards:** `DatabaseConnectionGuard.EnsureDevelopmentConnectionIsolated` rejects Development SQL Server if catalog is not **`LibravoxenDb`** or if it is **`LibravoxenQaDb`**.

### 3.3 QA (SQLite only — not TM4.2)

| Store | Provider | Location |
|-------|----------|----------|
| QA runtime | **Sqlite** | `%LOCALAPPDATA%\Libravoxen\QA\libravoxen.qa.db` |

Constants in `LibravoxenDatabaseNames` define **`LibravoxenQaDb`** for **future** QA SQL Server guards only. **Do not** point QA at `LibravoxenDb`. QA migration to SQL Server is **not approved**.

### 3.4 Design-time EF Core (`LibravoxenDbContextFactory`)

Set `LIBRAVOXEN_EF_CONNECTION` to a SQL Server connection string before `dotnet ef` commands. Default factory provider is **SqlServer** unless `LIBRAVOXEN_EF_PROVIDER=Sqlite`.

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
| **1. Create empty database** | DBA/developer | `CREATE DATABASE` for `[LibravoxenDb]` — see script §4.1 |
| **2. EF Core migrate** | Application or CLI | Applies `Migrations/SqlServer/*` to create/update schema |
| **3. Identity bootstrap** | Application startup | `Program.cs` runs `Migrate()` then `IIdentityBootstrap.InitializeAsync()` — roles + bootstrap admin **only if no active admin exists** |

**Startup** in `Program.cs` calls `db.Database.Migrate()` and identity bootstrap in Development, QA, and IntegrationTests environments.

### 4.1 Safe creation script (no drop, allowed names only)

`scripts/sqlserver/Create-LibravoxenDatabase.sql`

- **`@TargetCatalog`** must be exactly `LibravoxenDb` or `LibravoxenQaDb` (QA catalog only for **future** use).
- Creates the database **only if it does not exist**.
- **Never** drops or overwrites data.

Example (Express, integrated auth):

```powershell
sqlcmd -S ".\SQLEXPRESS" -E -i "scripts/sqlserver/Create-LibravoxenDatabase.sql" -v TargetCatalog="LibravoxenDb"
```

### 4.2 Identity transfer (historical / TM3)

Copying Identity from SQLite to SQL Server used `tools/DevelopmentIdentityTransfer` into **empty** Identity tables on `LibravoxenDb`. **Do not re-run** when preserving existing Development accounts on `LibravoxenDb`.

---

## 5. Running the application on SQL Server (Development)

1. Install and verify SQL Server (§2).  
2. Ensure `LibravoxenDb` exists (§4.1).  
3. Configure User Secrets connection string (§3.2).  
4. Bootstrap admin secrets are only required when **no** active administrator exists (see README *Authentication and Authorization*). Preserved TM3 Development accounts do not require bootstrap secrets.  
5. Run:

   ```powershell
   dotnet run --project src/Libravoxen.Api --launch-profile http
   ```

6. Verify: `GET http://localhost:5252/health/live` and `/health/ready` → 200.

Without a Development SQL connection string (secrets or env), startup fails when provider is SqlServer.

### 5.1 Common failures

| Symptom | Likely cause |
|---------|----------------|
| Startup refused: database must be `LibravoxenDb` | Connection string catalog wrong for Development SQL Server |
| Startup refused: QA database path | Development pointing at QA SQLite path — check configuration |
| Cannot open database / login failed | SQL Server not running, wrong instance name, or Windows account lacks login |
| Bootstrap admin error | No active admin and missing `BootstrapAdmin:*` secrets |
| A network-related or instance-specific error | Try `.\SQLEXPRESS` instead of `.` or verify instance name |

---

## 6. SQL Server integration tests (TM2 complete)

| Component | Location |
|-----------|----------|
| `LibravoxenWebApplicationFactory` | `tests/Libravoxen.IntegrationTests/Infrastructure/` — SQL Server host |
| `SqlServerWebApplicationFactory` | Alias of `LibravoxenWebApplicationFactory` |
| `SqlServerTestDatabase` | Master `.\SQLEXPRESS`, creates `LibravoxenIntegrationTests_{guid}` |
| `ConcurrentCheckoutWebApplicationFactory` | Extends SQL Server factory |
| Environment name | `IntegrationTests` |
| Guard | `DatabaseConnectionGuard.EnsureIntegrationTestSqlServerCatalog` |

### 6.1 Prerequisites

1. **SQL Server reachable** at `Server=.\SQLEXPRESS` (or change test connection constants locally — not committed here).  
2. **Windows authentication** with permission to `CREATE DATABASE` on the instance.  
3. **`SqlServerTestDatabase.EnsureSqlServerAvailableOrThrow()`** — clear error if Express is down.

### 6.2 Disposable database naming and safety

| Rule | Detail |
|------|--------|
| Prefix | `LibravoxenIntegrationTests_` + GUID |
| **Forbidden** | `LibravoxenDb`, `LibravoxenQaDb` — startup **refuses** protected catalogs |
| Lifecycle | Created in `InitializeAsync`, dropped in `DisposeAsync` |

### 6.3 Running integration tests

```powershell
dotnet test tests/Libravoxen.IntegrationTests/Libravoxen.IntegrationTests.csproj
```

If SQL Server is unavailable, fixture initialization throws — tests **fail explicitly**; they do not silently skip.

| Context | If SQL Server unavailable |
|---------|---------------------------|
| **CI (future TM7)** | **Fail the job** |
| **Local developer** | Install/start SQL Server Express or run unit tests only |

### 6.4 Application vs test defaults

| Host | Provider |
|------|----------|
| **Development API** | **SqlServer** → `LibravoxenDb` (with local connection string) |
| **QA API** | **Sqlite** → dedicated `.qa.db` file |
| **Integration tests** | **SqlServer** → disposable `LibravoxenIntegrationTests_*` |
| **Root `appsettings.json`** | **Sqlite** fallback when not overridden |

SQLite packages, migrations, and provider branches remain in the repository until a later approved milestone.

---

## 7. CI architecture recommendation (documentation only — TM7 implements)

No in-repository CI workflow exists today.

### 7.1 Recommendation

**Future TM7:** SQL Server service container on Linux-hosted CI with secrets for SQL auth, disposable catalog prefix `LibravoxenIntegrationTests_`.

**Alternative:** Self-hosted Windows runner with SQL Express.

**May require:** Making `SqlServerTestDatabase.MasterConnectionString` configurable via environment variable.

### 7.2 CI policy (required)

| Rule | Rationale |
|------|-----------|
| Integration tests that require SQL Server **must fail** the pipeline if SQL Server is unavailable | Prevents silent loss of coverage |
| Do not use default skip traits for required suites in CI | Gate merge on SQL Server jobs |

---

## 8. Environment cheat sheet

| Environment | `ASPNETCORE_ENVIRONMENT` | Provider | Data store |
|-------------|--------------------------|----------|------------|
| Development | `Development` | **SqlServer** | `LibravoxenDb` on `.\SQLEXPRESS` (connection via secrets/env) |
| QA | `QA` | **Sqlite** | `%LOCALAPPDATA%\Libravoxen\QA\libravoxen.qa.db` |
| Integration tests | `IntegrationTests` | **SqlServer** | `LibravoxenIntegrationTests_*` |
| Non-Development / fallback | varies | **Sqlite** (from `appsettings.json`) | `libravoxen.db` under API content root |

---

## 9. TM4 closure (verified)

**TM4 is FULLY COMPLETE.** The following was verified during TM4.2–TM4.3.1. Interactive HTTP login was executed by the **owner** (not by Cursor).

### 9.1 Development runtime

| Item | Verified value |
|------|----------------|
| Environment | Development |
| Provider | **SqlServer** (`appsettings.Development.json`) |
| Catalog | **`LibravoxenDb`** on `.\SQLEXPRESS` |
| Connection string | User Secrets or environment variables — **not committed** |
| Startup migrations | No pending SQL Server migrations at TM4.3 cutover |

### 9.2 Development Identity (preserved accounts)

Identity transfer was **not** rerun in TM4. Passwords were **not** reset in TM4.3.1. After HTTP tests, identity preservation **passed** (two users; one active Admin; one active Librarian; no duplicates).

| Account | Email | GUID | Role | HTTP |
|---------|-------|------|------|------|
| Admin | `m11-verify@libravoxen.local` | `51F15663-3FE3-4F65-AB85-A2028EF994A3` | Admin | Login **200**; `/api/auth/me` **200**; `/api/users` **200** |
| Librarian | `m11-lib-b9555deb@libravoxen.local` | `A8D4EEC9-1BB4-402B-AA32-5F6A6EE848FF` | Librarian | Login **200**; `/api/auth/me` **200**; `/api/authors` **200**; `/api/users` **403** |

Owner-run script: `scripts/verification/Run-Tm431-LiveDevelopmentHttpVerification.ps1` — **ALL CHECKS PASS**, exit code **0**.

### 9.3 Tests (TM4.3)

| Suite | Result |
|-------|--------|
| Solution build | Succeeded |
| Unit tests | **113** passed, 0 failed |
| Integration tests | **144** passed, 0 failed (disposable `LibravoxenIntegrationTests_*` only) |

### 9.4 Backups (TM4.2, verified again in TM4.3)

| Backup | Result |
|--------|--------|
| SQL Server `LibravoxenDb` COPY_ONLY | `RESTORE VERIFYONLY` **valid** |
| SQLite `libravoxen.db` timestamped copy | `PRAGMA integrity_check` **ok** |
| Original `src/Libravoxen.Api/libravoxen.db` | **Retained** |

### 9.5 Out of scope for TM4

- QA remains **SQLite**. QA was **not** runtime-tested in TM4. QA SQL Server migration is **not approved**.
- SQLite packages, provider branches, and migration chains **remain**.
- M10, production deployment, and SQLite retirement are **not** part of TM4.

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
| Live Development HTTP verification | `scripts/verification/Run-Tm431-LiveDevelopmentHttpVerification.ps1` |