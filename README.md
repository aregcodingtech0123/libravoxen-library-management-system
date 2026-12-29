# Libravoxen — Library Management & Lending System

Libravoxen is a backend-focused Library Management and Lending System built with **.NET 10** and **ASP.NET Core Web API**.

The project provides RESTful endpoints for managing books, physical book copies, library members, and lending operations. It focuses on clean architectural separation, reliable business rules, database-level constraints, automated testing, and API reliability.

**Project status:** Backend M0–M8.1 and Frontend M0–M1 completed. The React admin UI integrates with cookie authentication and CSRF protection. Development is ongoing.

## Tech Stack

| Category | Technology |
|---|---|
| Framework | .NET 10 |
| Backend | ASP.NET Core Web API |
| Frontend | React, TypeScript, Vite |
| ORM | Entity Framework Core 10 |
| Database | SQL Server (Development), SQLite (QA and `appsettings.json` fallback) |
| API Documentation | Swagger / OpenAPI |
| Testing | xUnit, Moq, Vitest, React Testing Library |
| Integration Testing | ASP.NET Core WebApplicationFactory |
| Data Access | EF Core, Repository Pattern |

## Architecture

The solution follows a four-layer architecture with a clear separation of responsibilities:

```text
Libravoxen/
│
├── frontend/                 # React admin UI (Vite)
├── src/
│   ├── Libravoxen.Domain/
│   ├── Libravoxen.Application/
│   ├── Libravoxen.Infrastructure/
│   └── Libravoxen.Api/
│
├── tests/
│   ├── Libravoxen.UnitTests/
│   └── Libravoxen.IntegrationTests/
│
└── Libravoxen.slnx
```

### Layer Responsibilities

- **Domain:** Core entities, business rules, domain exceptions, and domain logic.
- **Application:** Application services, use cases, DTOs, interfaces, and application exceptions.
- **Infrastructure:** Entity Framework Core, database context, entity configurations, migrations, and repository implementations.
- **API:** Controllers, middleware, dependency injection composition, HTTP handling, and API configuration.

The dependency direction keeps the Domain layer independent and prevents API controllers from directly accessing Entity Framework Core or concrete repository implementations.

## Features

### Book Management

- Create, retrieve, update, and delete books.
- Manage physical copies of books.
- Support one-to-many relationships between books and physical copies.
- Enforce unique ISBNs and copy barcodes.
- Prevent deletion of books with existing loan history.
- Calculate copy counts for book responses.

### Member Management

- Create, retrieve, and update library members.
- Support unique member numbers and normalized email addresses.
- Deactivate members instead of permanently deleting them.
- Preserve historical loan records when a member is deactivated.
- Prevent inactive members from checking out books.

### Loan Management

- Check out physical book copies to library members.
- Return borrowed copies.
- Retrieve loan details and loan history.
- Filter loans by member, book copy, active status, and overdue status.
- Calculate overdue status dynamically instead of storing a redundant database field.
- Enforce a maximum of **5 active loans per member**.

### Business Rules and Data Integrity

- A physical book copy can have at most one active loan.
- Only active members can check out books.
- A member cannot exceed the maximum active loan limit.
- Returning an already returned loan does not overwrite its original return timestamp.
- Database constraints provide an additional layer of protection against concurrent operations.
- SQLite-specific persistence errors are translated into application-level exceptions where appropriate.

### Pagination

List endpoints support database-level pagination.

| Parameter | Default | Constraints |
|---|---:|---|
| `page` | 1 | Must be greater than or equal to 1 |
| `pageSize` | 20 | Between 1 and 100 |

Paginated responses contain:

- `items`
- `page`
- `pageSize`
- `totalCount`
- `totalPages`

Filtering, counting, ordering, and pagination are performed at the database query level.

### API Reliability and Observability

- RFC 7807-style Problem Details responses.
- Consistent error handling and validation responses.
- Correlation ID middleware using `X-Correlation-ID`.
- Structured HTTP request logging.
- Liveness and readiness health checks.
- Trace identifiers included in error responses.
- Swagger documentation available in the Development environment.

## API Endpoints

### Books

| Method | Endpoint | Description |
|---|---|---|
| GET | `/api/books` | Get paginated books |
| GET | `/api/books/{id}` | Get a book by ID |
| POST | `/api/books` | Create a book |
| PUT | `/api/books/{id}` | Update a book |
| DELETE | `/api/books/{id}` | Delete a book |
| GET | `/api/books/{bookId}/copies` | Get copies of a book |
| POST | `/api/books/{bookId}/copies` | Add a physical copy |

### Members

| Method | Endpoint | Description |
|---|---|---|
| GET | `/api/members` | Get paginated members |
| GET | `/api/members/{id}` | Get a member by ID |
| POST | `/api/members` | Create a member |
| PUT | `/api/members/{id}` | Update a member |
| DELETE | `/api/members/{id}` | Deactivate a member |

### Loans

| Method | Endpoint | Description |
|---|---|---|
| GET | `/api/loans` | Get paginated loans |
| GET | `/api/loans/{id}` | Get a loan by ID |
| POST | `/api/loans/checkout` | Check out a book copy |
| POST | `/api/loans/{id}/return` | Return a borrowed book copy |

The loan listing endpoint supports the following filters:

```http
GET /api/loans?page=1&pageSize=20
GET /api/loans?memberId={guid}
GET /api/loans?bookCopyId={guid}
GET /api/loans?activeOnly=true
GET /api/loans?overdueOnly=true
```

Filters can also be combined.

### Health Checks

| Method | Endpoint | Description |
|---|---|---|
| GET | `/health` | General health check |
| GET | `/api/health` | API health endpoint |
| GET | `/health/live` | Application liveness check |
| GET | `/health/ready` | Database readiness check |

### Authentication (staff accounts)

| Method | Endpoint | Description |
|---|---|---|
| GET | `/api/auth/csrf-token` | Obtain antiforgery token for mutating requests |
| POST | `/api/auth/login` | Sign in (HTTP-only cookie) |
| POST | `/api/auth/logout` | Sign out |
| GET | `/api/auth/me` | Current staff account profile |
| POST | `/api/auth/change-password` | Change password for the signed-in account |

### System accounts (Admin only)

| Method | Endpoint | Description |
|---|---|---|
| GET | `/api/users` | Paginated staff accounts |
| POST | `/api/users` | Create a Librarian account |
| DELETE | `/api/users/{id}` | Deactivate a Librarian account |

## Authentication and Authorization

Backend **M8** adds **ASP.NET Core Identity** with **cookie-based authentication** for library staff who operate the management system.

- **System accounts** (`ApplicationUser`) are separate from **library members** (`Member`). Members borrow books; staff accounts manage the catalog, members, and loans.
- **Roles:** `Admin` and `Librarian`. Both roles can perform all library operations (books, copies, members, loans). Only `Admin` can list, create, and deactivate staff accounts.
- **No public registration.** Additional Librarian accounts are created by an administrator. The initial `Admin` is provisioned at startup via configuration (see below).
- **Sessions:** HTTP-only cookies, `SameSite=Lax`, ~30 minutes with sliding expiration. API clients receive `401 Unauthorized` / `403 Forbidden` instead of HTML redirects. Deactivating a staff account updates the Identity security stamp and validates it on every request, so existing sessions are revoked immediately.
- **CSRF:** Call `GET /api/auth/csrf-token`, then send the returned value in the `X-CSRF-TOKEN` header on every `POST`, `PUT`, `PATCH`, or `DELETE` request (including login). The Vite dev proxy continues to forward `/api` to the backend; configure the future frontend auth milestone to attach CSRF headers automatically.
- **Password policy:** minimum 12 characters with upper, lower, digit, and non-alphanumeric; lockout after 5 failed attempts for 15 minutes; login rate limiting by IP.

### Bootstrap administrator (local development)

The API project is configured with **User Secrets** (`UserSecretsId` in `Libravoxen.Api.csproj`). User Secrets load **only** when `ASPNETCORE_ENVIRONMENT=Development` (not in QA or Production).

Configure local development settings with **User Secrets** (never commit real passwords or private connection strings):

```powershell
dotnet user-secrets set "BootstrapAdmin:Email" "admin@libravoxen.local" --project src/Libravoxen.Api

dotnet user-secrets set "BootstrapAdmin:Password" "REPLACE_WITH_A_STRONG_PASSWORD" --project src/Libravoxen.Api

dotnet user-secrets set "BootstrapAdmin:DisplayName" "Libravoxen Administrator" --project src/Libravoxen.Api
```

If `dotnet user-secrets init` has not been run yet on a fresh clone, initialize once:

```powershell
dotnet user-secrets init --project src/Libravoxen.Api
```

On startup the application applies EF Core migrations, creates `Admin` / `Librarian` roles if missing, and creates the bootstrap `Admin` only when no active administrator exists. If the database has no active administrator and bootstrap settings are missing, startup fails with a clear error.

### SQL Server migration (M8.2)

The project is migrating from SQLite to **Microsoft SQL Server**. **M8.2.1** added provider selection and guards; **M8.2.2** adds the SQL Server schema, trigger, integration tests, and Development Identity transfer.

**TM1 (SQL Server environment readiness):** See [docs/operations/SQL-SERVER-ENVIRONMENT.md](docs/operations/SQL-SERVER-ENVIRONMENT.md) for installation options (Express / Developer / optional Docker), User Secrets, safe database creation (`scripts/sqlserver/Create-LibravoxenDatabase.sql`), integration-test prerequisites, and CI recommendations.

**TM2 (integration tests):** Complete — the integration test suite runs on **SQL Server** using disposable `LibravoxenIntegrationTests_*` catalogs on `.\SQLEXPRESS` (see *Run Tests* below).

**TM4:** **Fully complete.** Development uses **SqlServer** / **`LibravoxenDb`**. Live Admin and Librarian HTTP authentication and authorization were verified (owner-run `scripts/verification/Run-Tm431-LiveDevelopmentHttpVerification.ps1`). QA remains **SQLite**. SQLite has **not** been retired. See [docs/operations/SQL-SERVER-ENVIRONMENT.md](docs/operations/SQL-SERVER-ENVIRONMENT.md) §9.

| Environment | Database |
|---|---|
| Development | **`LibravoxenDb`** on local SQL Server (`.\SQLEXPRESS` recommended); `appsettings.Development.json` selects provider **SqlServer**; connection string via **User Secrets** or environment variables (not committed) |
| Development rollback | Original SQLite file `src/Libravoxen.Api/libravoxen.db` (retained for rollback/reference until SQLite retirement is separately approved) |
| QA | **SQLite only** (`libravoxen.qa.db` under `%LOCALAPPDATA%`) — **not** migrated to SQL Server; separate owner approval required |

Root `appsettings.json` still defaults `Database:Provider` to **Sqlite** (non-Development hosts and rollback). Development SQL Server connection configuration:

```powershell
dotnet user-secrets set "Database:Provider" "SqlServer" --project src/Libravoxen.Api

dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Server=.\SQLEXPRESS;Database=LibravoxenDb;Trusted_Connection=True;TrustServerCertificate=True" --project src/Libravoxen.Api
```

On many machines EF CLI and SqlClient connect more reliably with `Server=.\SQLEXPRESS` than `Server=.`. Do not commit connection strings or passwords.

#### Create the Development SQL Server database

On `.\SQLEXPRESS` (SQL Server 2025 Express is supported):

```powershell
sqlcmd -S ".\SQLEXPRESS" -E -Q "IF DB_ID('LibravoxenDb') IS NULL CREATE DATABASE [LibravoxenDb];"
```

Startup guards require Development SQL Server to use catalog **`LibravoxenDb`** only (not `LibravoxenQaDb`).

#### EF Core migrations (dual chains)

SQLite and SQL Server use **separate** migration folders and histories:

- `src/Libravoxen.Infrastructure/Migrations/Sqlite/` — existing SQLite chain (unchanged for QA/dev rollback).
- `src/Libravoxen.Infrastructure/Migrations/SqlServer/` — SQL Server baseline `InitialSqlServer` plus `EnforceMaxActiveLoansPerMemberSqlServer` (T-SQL trigger `trg_Loans_EnforceMaxActivePerMember`, error `MAX_ACTIVE_LOANS_PER_MEMBER`).

Design-time SQL Server commands must set `LIBRAVOXEN_EF_CONNECTION` and target `LibravoxenDb`:

```powershell
$env:LIBRAVOXEN_EF_CONNECTION = "Server=.\SQLEXPRESS;Database=LibravoxenDb;Trusted_Connection=True;TrustServerCertificate=True"

dotnet ef database update --project src/Libravoxen.Infrastructure --startup-project src/Libravoxen.Api --connection $env:LIBRAVOXEN_EF_CONNECTION
```

Do **not** apply SQLite-authored migrations to SQL Server.

**M9.2 catalog foundation** adds `Authors`, `BookAuthors`, `Categories`, `BookCategories`, `Publishers`, `Languages` (`IsoCode`: `tr`, `en`, `und`), extends `Books`, and seeds languages with stable IDs. Migrations: `AddCatalogFoundation*` plus `RenameLanguageIso6391ToIsoCode*` (column rename only; data unchanged). Legacy scalar `Author` backfill included; scalar `Book.Author` API unchanged until M9.4. `BookScalarAuthorSynchronizer` updates only the primary author (`AuthorOrder = 1`) when `Book.Author` changes. SQLite uses `Foreign Keys=True` and a connection interceptor; EF may log non-transactional `PRAGMA foreign_keys` steps during SQLite migrations — verify with `PRAGMA foreign_key_check` after migrate on disposable databases.

Design-time SQLite migrations:

```powershell
$env:LIBRAVOXEN_EF_PROVIDER = "Sqlite"
dotnet ef migrations add <Name> --project src/Libravoxen.Infrastructure --startup-project src/Libravoxen.Api
```

Loans use `UseSqlOutputClause(false)` on SQL Server so `UPDATE`/`return` works with the active-loan trigger.

#### Development Identity (preserved)

TM3 transferred Development Admin and Librarian accounts onto `LibravoxenDb`. **Do not re-run** `tools/DevelopmentIdentityTransfer`. TM4.3.1 confirmed HTTP login and role authorization for those existing accounts (GUIDs unchanged). Passwords stay in your password manager — never in git.

#### SQL Server integration tests

Tests use `ASPNETCORE_ENVIRONMENT=IntegrationTests`, provider `SqlServer`, and disposable catalogs named `LibravoxenIntegrationTests_*` on `.\SQLEXPRESS`. They refuse `LibravoxenDb` and `LibravoxenQaDb`.

#### Post-cutover verification

TM4.3.1 owner-run script (interactive PowerShell; API must already be running):

```powershell
.\scripts\verification\Run-Tm431-LiveDevelopmentHttpVerification.ps1
```

Expected: `/health/live` and `/health/ready` **200**; Admin login and `/api/users` **200**; Librarian `/api/authors` **200** and `/api/users` **403**.

#### Rollback to SQLite (Development)

1. Stop the API.
2. Remove or override `Database:Provider` in `appsettings.Development.json` (or set `Sqlite` via User Secrets if you override committed Development settings).
3. Set `ConnectionStrings:DefaultConnection` to `Data Source=libravoxen.db` via User Secrets or environment variables.
4. Start the API and confirm data in `src/Libravoxen.Api/libravoxen.db` (file retained as rollback/reference).
5. Do **not** drop `LibravoxenDb` unless you choose to later in a separately approved milestone.

Until the separate **frontend authentication** milestone ships, the React UI will receive `401` from protected endpoints when unsigned in. Health checks and login/CSRF endpoints remain anonymous.

## Getting Started

### Prerequisites

- [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0)
- [Node.js](https://nodejs.org/) (LTS) and npm
- Git

### Clone the Repository

```bash
git clone https://github.com/aregcodingtech0123/libravoxen-library-management-system.git

cd libravoxen-library-management-system
```

### Restore Dependencies

```bash
dotnet restore Libravoxen.slnx
```

### Build the Solution

```bash
dotnet build Libravoxen.slnx
```

### Run Tests

```bash
dotnet test Libravoxen.slnx
```

The solution contains separate unit and integration test projects. Integration tests use **SQL Server** (isolated `LibravoxenIntegrationTests_*` databases via `WebApplicationFactory`) — see [docs/operations/SQL-SERVER-ENVIRONMENT.md](docs/operations/SQL-SERVER-ENVIRONMENT.md). **SQL Server Express** (`.\SQLEXPRESS`) must be running for integration tests. The API uses **SQL Server** in the **Development** environment (`LibravoxenDb`); QA remains **SQLite**; root `appsettings.json` still documents a **Sqlite** fallback.

### Run the API

```bash
dotnet run --project src/Libravoxen.Api --launch-profile http
```

The HTTP profile listens on `http://localhost:5252`. When the API is running in the Development environment, Swagger UI is available at:

```text
http://localhost:5252/swagger
```

Use the URL and port reported by the application when it starts.

**Database migrations are applied automatically during application startup.** The effective database provider and connection string come from environment-specific configuration, User Secrets, and environment variables (never commit credentials).

Configure bootstrap administrator User Secrets (see [Authentication and Authorization](#authentication-and-authorization)) before the first run on a new database.

### Run the Frontend

From the repository root:

```bash
cd frontend
npm install
npm run dev
```

The Vite dev server proxies `/api/*` to `http://localhost:5252`, so start the API first. Open the URL shown by Vite (typically `http://localhost:5173`).

Sign in at `/login` using a staff account (bootstrap administrator or a librarian created by an admin). The SPA sends cookies with `withCredentials`, obtains CSRF tokens from `GET /api/auth/csrf-token`, and attaches `X-CSRF-TOKEN` on mutating API calls automatically.

Optional configuration: copy `frontend/.env.example` to `frontend/.env.local` and set `VITE_API_BASE_URL` when the UI is not served with the Vite proxy (for example, a production build against a remote API). Leave it empty for local development.

### Frontend Scripts

```bash
cd frontend
npm run dev      # development server
npm run build    # production build
npm run lint     # oxlint
npm run test     # Vitest
```

## Disposable QA Environment

Libravoxen includes an optional **disposable QA environment** for local, browser-based testing of **Admin** and **Librarian** authorization. It is separate from normal day-to-day development: it uses its own SQLite database, API port, and launch profile. You can delete the QA database and reprovision accounts when you need a clean slate.

### QA environment overview

The QA stack is intended for role-based authorization testing (for example, with a browser automation tool) without touching your normal development data.

- Uses a **dedicated SQLite database** under `%LOCALAPPDATA%`, not the repository-local development file.
- Does **not** modify, migrate, or seed the normal development database (`src/Libravoxen.Api/libravoxen.db`).
- Supports testing **Admin** vs **Librarian** API authorization (including `/api/users` restrictions).
- QA data is **disposable**; you can remove the QA database file and run provisioning again.

| Setting | Development | QA |
|---|---|---|
| API port | `5252` | `5253` |
| ASP.NET environment | `Development` | `QA` |
| Frontend command | `npm run dev` | `npm run dev:qa` |
| Database | `LibravoxenDb` on SQL Server (`.\SQLEXPRESS`) | SQLite: `%LOCALAPPDATA%\Libravoxen\QA\libravoxen.qa.db` |

### QA database isolation

- The QA SQLite database is stored at **`%LOCALAPPDATA%\Libravoxen\QA\libravoxen.qa.db`** (outside the Git repository).
- The QA API host (`ASPNETCORE_ENVIRONMENT=QA`) injects that path at startup and runs **`EnsureQaConnectionIsolated`** guards so the process **refuses** to start if the connection resolves to the normal development database, the wrong file name, or the wrong directory.
- **User Secrets are not loaded** for the `QA` environment (they are tied to `Development` only).
- **Bootstrap administrator creation does not run in QA** (`BootstrapAdmin` is empty in `appsettings.QA.json`). Provision QA staff accounts with the tool below before starting the QA API.
- EF Core **migrations apply only to whichever database the running instance is configured to use**; when you run the QA API, migrations target the QA file only.

> **Important:** Never run QA reset or provisioning steps against `src/Libravoxen.Api/libravoxen.db`. Keep normal development and QA workflows separate.

### QA account provisioning

From the **repository root**, create or verify the two fixed local QA accounts (requires `--qa`):

```powershell
dotnet run --project tools\QaAccountProvision\Libravoxen.QaAccountProvision.csproj -- --qa
```

| Email | Display name | Role |
|---|---|---|
| `qa-admin@libravoxen.local` | QA Admin | `Admin` |
| `qa-librarian@libravoxen.local` | QA Librarian | `Librarian` |

**Security notes:**

- Passwords are entered interactively in the terminal (masked input) when new accounts are created.
- Passwords are **not** stored in source code or committed configuration.
- Passwords and hashes are **not** written to application logs by this tool.
- If an account already exists, its password is **not** reset automatically; inactive accounts are **not** reactivated silently.
- Provisioning is **idempotent** for existing active accounts (roles are verified; missing roles may be assigned).
- The tool **requires `--qa`** and validates the database path before any work.
- Optional environment variables `LIBRAVOXEN_QA_ADMIN_PASSWORD` and `LIBRAVOXEN_QA_LIBRARIAN_PASSWORD` may be used only when **creating** new accounts (for example, non-interactive local automation). Treat them as secrets; clear them after use.

Verify accounts without changing passwords:

```powershell
dotnet run --project tools\QaAccountProvision\Libravoxen.QaAccountProvision.csproj -- --qa --verify-only
```

Passwords must satisfy the same Identity policy as production staff accounts (minimum 12 characters, upper, lower, digit, and non-alphanumeric).

### Starting the QA environment

Use **two separate PowerShell terminals**. Provision QA accounts **before** starting the QA API on a new database.

**Terminal 1 — QA backend**

```powershell
cd src\Libravoxen.Api
dotnet run --launch-profile http-qa
```

QA API base URL: `http://localhost:5253`. Swagger UI is also enabled in the QA environment at `http://localhost:5253/swagger`.

**Terminal 2 — QA frontend**

```powershell
cd frontend
npm run dev:qa
```

QA frontend: `http://localhost:5173` (sign in at `http://localhost:5173/login`).

The `dev:qa` script runs Vite in `qa` mode so the dev server proxies `/api` to **`http://localhost:5253`**. Optional override: set `VITE_API_PROXY_TARGET` to another API base URL before starting Vite.

### Starting the normal development environment

**Backend (development profile):**

```powershell
cd src\Libravoxen.Api
dotnet run --launch-profile http
```

Normal API: `http://localhost:5252`

**Frontend (default dev proxy to port 5252):**

```powershell
cd frontend
npm run dev
```

Normal frontend: `http://localhost:5173`

Both frontends use port **5173** by default, so you **cannot** run `npm run dev` and `npm run dev:qa` at the same time on the same machine without changing the Vite port. The two APIs **can** run together because they listen on **5252** and **5253**.

Use bootstrap User Secrets for the development database (see [Bootstrap administrator](#bootstrap-administrator-local-development)), not the QA provisioning tool.

### QA test accounts and authorization

QA accounts are for **local testing only**; do not use them in shared or production environments.

- **`Admin`:** full library staff access plus **staff account management** (`GET`/`POST`/`DELETE` `/api/users`).
- **`Librarian`:** access to books, members, and loans endpoints, but **`GET /api/users` returns `403 Forbidden`**.
- The **backend enforces authorization on every API request** regardless of frontend route guards. A `403` on a forbidden endpoint does **not** sign the user out; the session remains valid for permitted endpoints.

### Resetting the disposable QA database

1. **Stop** the QA API process (`http-qa` profile).
2. Delete **only** the QA database files (not the development database):

```powershell
$qaDir = Join-Path $env:LOCALAPPDATA "Libravoxen\QA"

Remove-Item "$qaDir\libravoxen.qa.db" -Force -ErrorAction SilentlyContinue
Remove-Item "$qaDir\libravoxen.qa.db-wal" -Force -ErrorAction SilentlyContinue
Remove-Item "$qaDir\libravoxen.qa.db-shm" -Force -ErrorAction SilentlyContinue
```

3. Run [QA account provisioning](#qa-account-provisioning) again with `--qa` to recreate roles and accounts.

> **Never** point these commands at `src/Libravoxen.Api/libravoxen.db` or any path outside `%LOCALAPPDATA%\Libravoxen\QA\`.

## Testing

Testing covers both application logic and API/database integration.

Important test scenarios include:

- CRUD operations for books and members.
- Book copy management and data validation.
- Checkout and return workflows.
- Concurrent checkout attempts for the same physical copy.
- Maximum active loan limit enforcement, including concurrent requests.
- Overdue loan calculations.
- Pagination and filtering.
- Database constraint handling.
- Health checks and API error responses.
- Correlation ID behavior.
- Authentication, authorization, CSRF, account management, and bootstrap provisioning.

## Design Decisions

Some important design decisions in this project include:

- **Availability is derived from loan records:** No separate `IsAvailable` property is maintained on book copies.
- **Active loans are identified by `ReturnedAtUtc == null`:** This keeps loan status consistent with the lending history.
- **Database-level concurrency protection:** A SQLite partial unique index prevents multiple active loans for the same physical copy.
- **Database-enforced loan limits:** A SQLite trigger provides an additional safeguard for the maximum active loan count.
- **Dynamic overdue calculation:** Overdue status is calculated using the due date and current time.
- **TimeProvider abstraction:** Time-dependent business logic can be tested deterministically.
- **Application-defined interfaces:** Infrastructure implements persistence abstractions defined by the Application layer.
- **Explicit error translation:** Database-specific constraint errors are translated at the Infrastructure boundary.

## Current Scope

Libravoxen covers core library management, lending workflows, and staff authentication end to end (cookie sessions, CSRF, Admin/Librarian roles, login UI, protected routes, and admin account management in the React SPA).

Docker, CI/CD, and production deployment remain out of scope. Forgot-password, public registration, and MFA are not implemented.

## License

No license has been specified for this repository yet.