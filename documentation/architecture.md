# Architecture

The system is a single-page Angular application talking to an ASP.NET Core 9 Web API backed by SQL Server. The API
is the only authority for business rules and authorization; the browser mirrors validation for a better experience
but never decides anything that matters (for example, it never sends a time for check-in).

> Diagrams are written in Mermaid (`documentation/diagrams/*.mmd`) and exported to SVG and PNG next to their sources, so
> they can be read without a Mermaid renderer. Regenerate them with `scripts/export-diagrams.ps1` (or `.sh`).

## Context and containers

![System context](diagrams/c4-context.svg)

![Containers](diagrams/c4-containers.svg)

| Container | Technology | Responsibility |
|---|---|---|
| Web | Angular 19 + Angular Material 19, served by unprivileged nginx | UI for both roles; nginx serves the SPA with a strict CSP and reverse-proxies `/api`, `/swagger` and `/health`, so the browser sees one origin (no CORS, relative `/api` URLs) |
| API | ASP.NET Core 9 Web API | Authentication (Identity + JWT + rotating refresh cookie), authorization policies, validation, business rules, auditing, exports, rate limiting |
| Database | SQL Server 2022 (LocalDB for development) | Users and roles, employees, attendance, refresh tokens, audit log; the unique index `UX_Attendance_Employee_Date` is the final defense against duplicate check-ins |
| File storage | A Docker volume (or a folder outside the web root) | Signature PNGs with random names, served only through authorized endpoints |

Deployment options: Docker Compose (primary, see the [installation guide](installation-guide.md)) or IIS (documented
alternative).

## Backend layers

![Backend layers](diagrams/backend-layers.svg)

The solution uses the five projects named in spec §11, following Clean Architecture:

| Project | Contains | Depends on |
|---|---|---|
| `EmployeeManagement.Domain` | Entities with behavior and invariants (`Employee`, `AttendanceRecord`, `AuditLog`), pure policies (`CheckInPolicy`, `WeekCalculator`, `AgeCalculator`, `NationalIdMasker`) | nothing (no packages) |
| `EmployeeManagement.Application` | Services (employees, attendance, signatures), the auth contract (`IAuthService`, DTOs, validators), FluentValidation validators, DTOs, `Result`/`Error`, options, abstractions (repositories, queries, clock, file storage) | Domain |
| `EmployeeManagement.Infrastructure` | EF Core `AppDbContext` and configurations, interceptors, specific repositories + unit of work, query projections, Identity and `AuthService` (login, refresh rotation, password change: it needs Identity's EF stores, so it lives next to them), JWT and refresh tokens, SkiaSharp image processing, CSV/XLSX exporters, the business clock | Application, Domain |
| `EmployeeManagement.Api` | Thin controllers, `Result` → HTTP mapping, auth policies, rate limiting, security headers, ProblemDetails, Swagger, startup guards; the composition root | Application, Infrastructure |
| `EmployeeManagement.Tests` | xUnit unit tests and integration tests on real SQL Server | all |

The dependency rule is enforced by a test (`LayerDependencyTests`). MediatR and AutoMapper are deliberately not used:
plain services and explicit mapping are easier to read and test, and both libraries now have commercial licences.

## Request flow

- **Commands** (create, update, check-in…): controller (bind → authorize → call the service) → application service
  (rules, orchestration, audit scope) → domain entity (invariants) → specific repository + `IUnitOfWork` (EF Core) →
  SQL Server. Multi-step writes (employee + Identity user) run inside `ExecuteInTransactionAsync`, which wraps the
  EF Core execution strategy.
- **Queries** (lists, boards, dashboard): controller → `I*Queries` in Infrastructure → `AsNoTracking` projections
  straight into DTOs, paged and sorted on the server with whitelisted sort keys.
- **Results:** expected failures are `Result` errors with a stable `code`; `ApiControllerBase` maps them to
  RFC 9457 ProblemDetails with the right status (400/401/403/404/409/413/422/429). Unexpected exceptions go to the
  global exception handler and return a generic 500 without internals.

### Check-in

![Check-in sequence](diagrams/sequence-check-in.svg)

The order is exactly spec §4.2: authenticate → server time in the business time zone → active account → time window →
duplicate → insert. The employee ID comes only from the JWT, and the SQL Server unique index turns a race between two
simultaneous check-ins into the same "You have already checked in today." answer (proven by a 20-parallel-request test).

### Login and session refresh

![Login and refresh sequence](diagrams/sequence-login-refresh.svg)

The access token (15 minutes) lives only in memory in the SPA. The refresh token (7 days) is an `HttpOnly; Secure;
SameSite=Strict` cookie scoped to `/api/auth`, stored as a SHA-256 hash, rotated on every use; presenting an already
rotated token revokes the whole token family. A page reload restores the session with one refresh call.

## Cross-cutting concerns

| Concern | Implementation |
|---|---|
| Time | `TimeProvider` → `IBusinessClock` (`Attendance:TimeZoneId`, default `Asia/Dubai`). App code never calls `DateTime.Now`/`UtcNow`. A demo clock (Development/Demo only, refused in Production) shifts server time for demonstrations |
| Validation | FluentValidation in Application; a filter returns `ValidationProblemDetails` with camelCase field keys so Angular can show errors under the right field |
| Errors | `Result`/`Error` with stable codes; ProblemDetails for every error, including 401/403/404/429 from the framework |
| Auditing | An EF Core interceptor writes `AuditLogs` with old/new values for employee changes (National ID masked); explicit audit entries cover password resets, role changes and attendance corrections |
| Concurrency | `rowversion` on employees and attendance; a stale update returns 409 |
| Database errors | SQL unique violations (2601/2627) become a typed exception mapped to field-level 409 errors |
| Logging | Serilog to the console with trace IDs; request bodies are never logged and National IDs never appear in logs (log-leak test) |
| Configuration | Strongly typed options validated at startup; startup guards refuse unsafe Production settings (weak JWT key, demo clock, demo data, HTTP) |

## Frontend

- Angular 19 standalone components, `OnPush` everywhere, signals (`input()`, `computed`, `signal`), the new control flow,
  typed reactive forms, functional guards and interceptors, lazy-loaded feature routes. No NgRx: state lives in small
  per-feature services and signal-based loaders.
- Interceptors (in order): loading bar → error toast → refresh-and-retry once → bearer token. A 401 triggers a single
  shared refresh for all concurrent requests.
- Role areas are separate lazy chunks (`/admin/*` needs the Admin role, `/me/*` an employee profile) guarded with
  `canMatch`, so employees never even download admin code. Guards are UX only; the API enforces everything again.
- Responsive layout: side navigation and tables on desktop, an overlay navigation and cards on phones (< 600 px).
- Material 3 theme generated from the spec colours (navy `#052d49`, teal `#008c95`), light and dark modes; fonts and
  icons are self-hosted so the nginx CSP can stay `'self'`.
