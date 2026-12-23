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
| Database | SQLite |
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

Configure a one-time bootstrap administrator with **User Secrets** (never commit real passwords):

```powershell
dotnet user-secrets init --project src/Libravoxen.Api

dotnet user-secrets set "BootstrapAdmin:Email" "admin@libravoxen.local" --project src/Libravoxen.Api

dotnet user-secrets set "BootstrapAdmin:Password" "REPLACE_WITH_A_STRONG_PASSWORD" --project src/Libravoxen.Api

dotnet user-secrets set "BootstrapAdmin:DisplayName" "Libravoxen Administrator" --project src/Libravoxen.Api
```

On startup the application applies EF Core migrations, creates `Admin` / `Librarian` roles if missing, and creates the bootstrap `Admin` only when no active administrator exists. If the database has no active administrator and bootstrap settings are missing, startup fails with a clear error.

Until the separate **frontend authentication** milestone ships, the React UI will receive `401` responses from protected library endpoints when used without signing in. Health checks and login/CSRF endpoints remain anonymous.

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

The solution contains separate unit and integration test projects. Integration tests use SQLite and ASP.NET Core WebApplicationFactory to verify API behavior and database interactions.

### Run the API

```bash
dotnet run --project src/Libravoxen.Api --launch-profile http
```

The HTTP profile listens on `http://localhost:5252`. When the API is running in the Development environment, Swagger UI is available at:

```text
http://localhost:5252/swagger
```

Use the URL and port reported by the application when it starts.

**Database migrations are applied automatically during application startup.** The SQLite connection is configured through the application's configuration.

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