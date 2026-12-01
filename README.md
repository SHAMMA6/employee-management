# Employee Management & Attendance System

[![CI](https://github.com/SHAMMA6/employee-management/actions/workflows/ci.yml/badge.svg)](https://github.com/SHAMMA6/employee-management/actions/workflows/ci.yml)

Admin-managed employee records with secure, time-window-enforced daily check-in and weekly hour summaries.
**ASP.NET Core 9 · EF Core 9 · SQL Server · Angular 19 · Angular Material 19** — responsive, role-based, audited.

| Admin dashboard | Employee check-in (phone) | Employees (phone) |
|---|---|---|
| <img src="documentation/screenshots/admin-dashboard.png" alt="Admin dashboard" width="440"> | <img src="documentation/screenshots/employee-dashboard-mobile.png" alt="Employee dashboard on a phone" width="180"> | <img src="documentation/screenshots/admin-employees-mobile.png" alt="Employee list on a phone" width="180"> |

## Contents

[Features](#features-by-role) · [Tech stack](#tech-stack) · [Quick start](#quick-start) · [Demo accounts](#demo-accounts) ·
[Architecture](#architecture) · [Assumptions & decisions](#assumptions--decisions) ·
[Spec gaps found & resolved](#spec-gaps-found--resolved) · [Traceability matrix](#requirements-traceability-matrix) ·
[Security](#security) · [Testing](#testing) · [Project structure](#project-structure) ·
[Known limitations](#known-limitations--future-work) · [Documentation](#documentation)

## Features by role

**Administrator**
- Dashboard with the six specified KPIs (active employees, checked in / not checked in today, late arrivals, attendance
  records this week, average weekly working hours) plus missing check-outs, a six-week trend chart and today's board.
- Employees: create (account + temporary password shown once), view, edit (optimistic concurrency), activate/deactivate,
  reset password, soft delete with a confirmation dialog; server-side search, filters, sorting and paging.
- Field validation for every spec field (Unicode names, E.164 phones, normalized unique National ID, date of birth with
  computed age), mirrored in the UI with server errors shown under the right field.
- Signatures: upload, replace or remove (PNG/JPEG ≤ 1 MB, validated and re-encoded on the server).
- Attendance: daily board (date, status, employee filters), history with CSV/Excel export, weekly totals, corrections
  with a required reason; late arrivals and missing check-outs are flagged.
- Audit log with filters and a field-by-field before → after view (National IDs masked).

**Employee**
- Dashboard with a live clock synced to the server in the business time zone, the check-in window and countdown,
  check-in/check-out with the server's exact message, today's status and worked time, and the week against the target.
- Weekly attendance history with per-day statuses and totals.
- Profile with masked National ID and computed age (read-only), and signature capture by upload or drawing.

**Both**: light/dark theme, desktop and mobile layouts, skeletons, empty and error states, toasts, keyboard and
screen-reader friendly components.

## Tech stack

| Layer | Technology |
|---|---|
| Backend | ASP.NET Core 9 Web API, EF Core 9 (SQL Server), ASP.NET Core Identity + JWT (refresh-token rotation), FluentValidation, Serilog, Swagger (Swashbuckle), SkiaSharp, CsvHelper, ClosedXML |
| Frontend | Angular 19 (standalone components, signals, OnPush), Angular Material 19 (Material 3), typed reactive forms, ng2-charts, signature_pad |
| Database | SQL Server 2022 (LocalDB for local development) |
| Tests | xUnit, Moq, FluentAssertions 7, `FakeTimeProvider`, real SQL Server integration tests; Jasmine/Karma |
| Delivery | Docker Compose (nginx + API + SQL Server), IIS (documented alternative), GitHub Actions CI with a Docker smoke test |

## Quick start

### Docker (recommended)

```powershell
./scripts/setup.ps1          # macOS/Linux: ./scripts/setup.sh — generates .env secrets and prints the demo logins
docker compose up --build    # then open http://localhost:8080
```

Use Chrome, Edge or Firefox (they accept the `Secure` session cookie on `http://localhost`). Swagger:
<http://localhost:8080/swagger>.

### Local development

```powershell
./scripts/setup.ps1                                                   # user-secrets + demo logins
dotnet run --project backend/EmployeeManagement.Api --launch-profile https   # https://localhost:7080, LocalDB
cd frontend/employee-management-ui; npm ci; npm start                 # http://localhost:4200 (proxies /api)
```

Details, configuration reference, IIS deployment and a production checklist:
[documentation/installation-guide.md](documentation/installation-guide.md).

## Demo accounts

Credentials are **generated on your machine** by `scripts/setup` (written to the git-ignored `.env` and to .NET
user-secrets); none are committed. Demo data exists only in Development and the Docker demo.

| Account | Sign in with | Password |
|---|---|---|
| Administrator | `admin` or `admin@example.com` | `SEED_ADMIN_PASSWORD` (printed by the setup script) |
| Employees | `EMP-00002` … `EMP-00013` or their email | `SEED_DEMO_USER_PASSWORD` |
| Inactive employee | `EMP-00013` | shows "Your account is inactive. Please contact the administrator." |

To demonstrate the check-in window at any hour, sign in as the admin and use **Demo tools** in the user menu to set the
server's business time (e.g. 08:00 or 09:15).

## Architecture

![Containers](documentation/diagrams/c4-containers.svg)

Clean Architecture with the five projects of spec §11 (Domain ← Application ← Infrastructure, Api as the composition
root), thin controllers, application services, specific repositories with a unit of work, and `AsNoTracking`
projections for queries. The Angular SPA and the API share one origin behind nginx. See
[architecture.md](documentation/architecture.md) (context, layers, check-in and login sequences) and
[database-schema.md](documentation/database-schema.md) (ERD, indexes, constraints).

## Assumptions & decisions

The specification leaves several points open; these are the decisions applied (all configurable values are in
`appsettings.json`, see the installation guide).

| ID | Topic | Decision |
|---|---|---|
| D-01 | Attendance model | Check-in **and** check-out; weekly hours = Σ(check-out − check-in) in whole minutes |
| D-02 | 9:00 AM boundary | Check-in allowed when **07:30:00 ≤ local time ≤ 09:00:00**, second precision (09:00:00.9 allowed, 09:00:01 rejected) |
| D-03 | Late arrival | After **08:30:00** → `Late`, otherwise `Present` (inside the window, since nothing after 9:00 is accepted) |
| D-04 | Business time zone | `Asia/Dubai` (IANA), validated at startup; timestamps stored in UTC; `AttendanceDate` is the business-local date |
| D-05 | Week | Monday–Sunday; working days Mon–Fri (only for Absent/Day-off display); weekly target 40 h for progress display |
| D-06 | Check-out | Once per day on the same business date, any time after check-in; a past day without check-out is flagged and counts 0 minutes until an admin corrects it |
| D-07 | Delete vs deactivate | Delete = **soft delete** (hidden everywhere, login disabled, sessions revoked, attendance and audit kept; National ID and email stay reserved). Deactivate is reversible |
| D-08 | User accounts | Creating an employee always creates the account; email is a required field; user name = employee number; a strong temporary password is returned once and must be changed at first sign-in |
| D-09 | Employee number | `EMP-#####` from a SQL Server sequence (safe under concurrency), immutable |
| D-10 | Signatures | PNG/JPEG ≤ 1 MB and ≤ 2000×2000 px; magic bytes + full decode + re-encode to PNG; random file names outside the web root; employees may add one only when none exists; admins can upload, replace or remove at any time |
| D-11 | Protected identity fields | The employee profile is read-only for employees (no approval workflow) |
| D-12 | Admin self-service | The seeded admin is linked to an employee profile, so admins can check in too |
| D-13 | National ID | Normalized (trim, no spaces/hyphens, upper case), `^[A-Z0-9]{5,20}$`, unique, masked as `••••••••1234` everywhere except the admin edit form |
| D-14 | Phone | Validated with libphonenumber, default region AE, stored as E.164 |
| D-15 | Names | 2–50 characters, Unicode letters (Arabic included) plus space, `'`, `-`, `.` |
| D-16 | Date of birth | Not in the future, age 18–100; age always computed |
| D-17 | Average weekly working hours | Completed hours this week of active employees ÷ active employees with at least one record this week (shown in a tooltip) |
| D-18 | Check-in order | Exactly spec §4.2: authenticate → server time → **active** → window → duplicate → insert; the unique index is the final defense |
| D-20 | Tokens | 15-minute access JWT kept in memory; 7-day refresh token in an HttpOnly, Secure, SameSite=Strict cookie, rotated on every use, reuse revokes the family |
| D-21 | Versions | Angular 19 + .NET 9 as the spec recommends, although both are now out of vendor support (see Known limitations) |
| D-22 | Architecture | Spec §11 projects; no MediatR/AutoMapper (commercial licences, not needed) |
| D-23 | Demo clock | Development/Demo-only adjustable server clock with a UI banner; startup fails if enabled in Production |
| D-24 | Integration test database | Real SQL Server (LocalDB or a container), never EF InMemory (it ignores unique indexes) |
| D-25 | Deployment | Docker Compose primary, IIS documented |
| D-28 | Self & last-admin protection | An admin cannot delete/deactivate themself; the last active admin cannot be removed, deactivated or demoted |
| D-29 | Check-in button | Never hidden; de-emphasized when it will not succeed, but still calls the API so the server's exact message is shown |
| D-30 | Secrets | Nothing secret is committed; `scripts/setup` generates them; Production refuses weak or missing secrets |
| D-31 | Angular 19 advisories | CI accepts only the reviewed advisories that need SSR/hydration/i18n (unused here) and fails on any new high/critical one |

## Spec gaps found & resolved

| Gap in the specification | Resolution |
|---|---|
| Whether exactly 9:00:00 AM is allowed ("the business must confirm") | Inclusive to the second (D-02), configurable, with boundary tests at 07:29:59, 07:30:00, 09:00:00, 09:00:00.9, 09:00:01 |
| "Late arrivals" are required, but anything after 9:00 is rejected | Late = after 08:30 inside the window (D-03) |
| The sample check-in code skips the **active-account** check | The service checks it first, as the spec's numbered steps require (D-18), with a test that an inactive employee is refused even inside the window |
| The sample always writes `Present` | Status is `Present` or `Late` from the server time |
| The sample catches every `DbUpdateException` as a duplicate | Only a unique-index violation on `UX_Attendance_Employee_Date` becomes "You have already checked in today."; other errors stay errors |
| Check-out is not defined, but weekly hours need it | Check-in + check-out model with explicit rules and missing check-out flags (D-01, D-06) |
| Business time zone and week definition are not specified | `Asia/Dubai`, Monday–Sunday, Mon–Fri working days, all configurable (D-04, D-05) |
| Delete vs deactivate behaviour | Soft delete that keeps history vs reversible deactivation (D-07) |
| "Create or activate a user account" without login or email fields | Email added as a required field; user name = employee number; temporary password + forced change (D-08) |
| How employee numbers are generated | SQL Server sequence, not `MAX()+1` (D-09) |
| "Average weekly working hours" has no formula | Explicit formula shown in the UI (D-17) |
| Refresh-token rotation is required but the schema has no table | `RefreshTokens` table with hashed tokens and families |
| National ID format and phone normalization are unspecified | Normalization + pattern for National IDs (D-13), E.164 via libphonenumber (D-14) |
| "Protected identity fields should not be editable without explicit approval" | Read-only for employees; approval workflow listed as out of scope (D-11) |
| The recommended stack (Angular 19, .NET 9) is out of vendor support | Kept for spec compliance; upgrade path documented (D-21) |

## Requirements traceability matrix

Evidence: **code** · **test** (backend test class / *Angular spec*) · **doc**.

| ID | Requirement (spec) | Evidence |
|---|---|---|
| R-01 | Two roles with separated responsibilities | `Api/Infrastructure/AuthorizationPolicies.cs` · `EmployeeAccessTests`, `SessionTests.AdminEndpoint_AsEmployee_Returns403_AndAsAdmin_Returns200` · [security](documentation/security.md) |
| R-02 | Admin dashboard: 6 KPIs | `Persistence/Queries/DashboardAndAuditQueries.cs`, `features/admin/dashboard` · `AttendanceAdminApiTests.Dashboard_OnAKnownFixture_ReturnsTheExpectedNumbers`, *admin-screens.spec* · [user guide](documentation/user-guide.md#dashboard) |
| R-03 | Add / view / edit / deactivate / delete employees | `Application/Employees/EmployeeService.cs`, `features/admin/employees` · `EmployeesApiTests` · user guide |
| R-04 | Search, filter, sort, paginate | `Persistence/Queries/EmployeeQueries.cs`, `employee-list.component.ts` · `EmployeeListTests`, *employee-list.component.spec* |
| R-05 | Optional signature upload by admin | `Application/Signatures`, `employee-details.component.ts` · `SignatureApiTests.AdminUpload_ValidImage_IsStoredAsAFreshPng` |
| R-06 | Create/activate account, reset password | `EmployeeService`, `temp-password-dialog.component.ts` · `EmployeesApiTests.Create_ValidEmployee_…`, `…ResetPassword_…`, *employee-actions.service.spec* |
| R-07 | Confirmation dialog + clear feedback before deletion | `employee-actions.service.ts`, `shared/ui/confirm-dialog.component.ts` · *employee-actions.service.spec* (cancel/confirm), *confirm-dialog.component.spec* |
| R-08 | Field validation (first/last name, phone, National ID, DOB, signature, role, status) | `Application/Employees/EmployeeValidators.cs`, `employee-validators.ts` · `EmployeeValidatorTests`, *employee-validators.spec* |
| R-09 | Store date of birth, compute age | `Domain/Shared/AgeCalculator.cs` · `AgeCalculatorTests` |
| R-10 | Daily attendance filtered by date, employee, status | `daily-board.component.ts`, `AttendanceQueries` · `AttendanceAdminApiTests.DailyBoard_…`, *admin-screens.spec* |
| R-11 | Weekly totals and attendance trends | `weekly-summary.component.ts`, `trends-chart.component.ts` · `AttendanceAdminApiTests.WeeklySummaryPerEmployee_TotalsTheWeek`, `AttendanceRulesTests` |
| R-12 | Late arrivals and missing check-outs | `Domain/Attendance/CheckInPolicy.cs`, status chips · `CheckInPolicyTests.CheckIn_At083001_IsAcceptedAsLate`, `AttendanceRulesTests.WeeklySummary_…ExcludesMissingCheckOuts` |
| R-13 | Export to Excel or CSV | `Infrastructure/Export/AttendanceExporters.cs`, history export buttons · `ExportTests`, `AttendanceAdminApiTests.ExportCsv_…`, *attendance-history.component.spec* |
| R-14 | Employee profile: name, phone, masked NID, age, signature | `MeController.Profile`, `profile.component.ts` · `EmployeeAccessTests.Employee_SeesOnlyTheirOwnProfile_…`, *employee-screens.spec* |
| R-15 | Current week, weekly history, weekly hours | `my-attendance.component.ts`, dashboard week card · `CheckInApiTests.WeeklySummary_ShowsAStatusPerDayAndTotals`, *employee-screens.spec* (week navigation) |
| R-16 | Protected identity fields | read-only profile; no self-service update endpoint · `SelfServiceRouteTests` |
| R-17 | Check-in steps 1–6 | `Application/Attendance/AttendanceService.cs`, `CheckInPolicy` · `AttendanceServiceTests`, `CheckInApiTests` · [sequence](documentation/architecture.md#check-in) |
| R-18 | The three exact messages | `AttendanceErrors.cs`, `AuthErrors` · `CheckInApiTests.CheckIn_At0800_…409WithTheExactText`, `…CheckIn_At0915_Returns422WithTheExactText`, `LoginTests.Login_WhenAccountIsInactive_Returns403WithTheExactSpecMessage`, *employee-screens.spec* |
| R-19 | Employee signature upload or canvas drawing, validated on the server | `signature-capture.component.ts`, `signature-pad.component.ts`, `SkiaImageProcessor.cs` · `SignatureApiTests.EmployeeSelfUpload_FirstSucceeds_SecondReturns409`, *employee-screens.spec* |
| R-20 | Schema: Users, Roles/UserRoles, Employees, AttendanceRecords, AuditLogs | `Persistence/Configurations`, migration `InitialCreate` · `DbInitializerTests` · [schema](documentation/database-schema.md) |
| R-21 | Unique National ID & employee number, DOB check, row version | `EmployeeConfiguration` · `EmployeePersistenceTests`, `EmployeesApiTests.Update_WithStaleRowVersion_…` |
| R-22 | `UX_Attendance_Employee_Date` | `AttendanceRecordConfiguration` · `AttendancePersistenceTests.SaveAttendance_SameEmployeeSameDate_IsRejectedByTheSpecIndex` |
| R-23 | Audit: creation, profile changes, delete/deactivate, corrections, signatures | `AuditTrailInterceptor.cs`, `IAuditScope` · `AuditTrailTests`, `AttendanceAdminApiTests.Correction_…IsAudited` |
| R-24 | All spec API endpoints | `Api/Controllers` · integration tests per controller · [API guide](documentation/api-guide.md) |
| R-25 | Self-service ID from the JWT, never the request | `MeController`, `AttendanceController` · `SelfServiceRouteTests`, `CheckInApiTests.MeEndpoints_IgnoreAnyEmployeeIdInTheRequest` |
| R-26 | Authorization matrix | policies on every controller · `EmployeeAccessTests`, `AttendanceAdminApiTests.AdminAttendanceRoutes_AsEmployee_Return403` |
| R-27 | Authorization enforced by the API | fallback policy = authenticated · `SessionTests.ProtectedEndpoint_WithoutToken_Returns401ProblemDetails` |
| R-28 | Server time, business time zone, database as final defense | `Infrastructure/Time/BusinessClock.cs` · `BusinessClockTests`, `CheckInApiTests.ConcurrentCheckIns_20AtOnce_GiveExactlyOne201And19Conflicts` |
| R-29 | 9:00:00 boundary decision | D-02 · `CheckInPolicyTests.CheckIn_At0900…`, `…At090001…` |
| R-30 | Minimum security controls (14) | [security.md](documentation/security.md) (control → code → test) |
| R-31 | Admin screens (8) and employee screens (6) | `features/admin`, `features/employee`, `features/auth` · [user guide](documentation/user-guide.md) |
| R-32 | Desktop & mobile layouts | `core/layout/shell.component.*`, cards on handsets · *employee-list.component.spec* (table ↔ cards), [screenshots](documentation/screenshots) |
| R-33 | Loading/skeletons, toasts, inline validation, accessibility | `shared/ui` (skeleton, error panel, empty state), `NotificationService`, aria-live regions · *component specs* |
| R-34 | Project structure (spec §11) | `backend/`, `frontend/`, `database/`, `documentation/` · `LayerDependencyTests` |
| R-35 | Unit tests (9 bullets) | [testing.md](documentation/testing.md#unit-tests-spec-12) |
| R-36 | Integration tests (6 bullets) | [testing.md](documentation/testing.md#integration-tests-spec-12) |
| R-37 | Acceptance scenarios (8) | [testing.md](documentation/testing.md#acceptance-scenarios-spec-12) |
| R-38 | Submission items (source, migrations, seed, diagrams, API docs, guides, security, tests, screenshots) | this README and [documentation](documentation) |
| R-39 | Demo | demo video link (below) |
| R-40 | Definition of done | CI badge (build, tests, lint, audit, Docker smoke) |
| R-41 | Recommended stack | [Tech stack](#tech-stack) |

## Security

All 14 minimum security controls are implemented and tested; highlights: Identity password hashing and lockout,
short-lived JWT + rotating HttpOnly refresh cookie with reuse detection, deny-by-default authorization, login and
check-in rate limits, server-side signature validation with re-encoding and random file names, National ID masking in
UI, logs and audit (with a log-leak test), audit trail, parameterized EF Core access with sort whitelists, server-only
time rules, secrets outside git with Production startup guards, security headers and a strict CSP.
Full matrix with evidence: [documentation/security.md](documentation/security.md).

## Testing

```bash
dotnet test backend/EmployeeManagement.sln                                    # 360 tests: unit + integration (LocalDB)
dotnet test backend/EmployeeManagement.sln --filter "Category!=Integration"   # unit only
npm --prefix frontend/employee-management-ui run test:ci                      # 176 Angular tests
```

Highlights: every spec §12 unit, integration and acceptance bullet maps to named tests; 20 parallel check-ins produce
exactly one record; pagination is stable across 25 identical names; the raw National ID never reaches the logs.
Final QA: the full demo script passes end to end in a real browser, every screen has no horizontal scrolling at 375,
768 and 1440 px, axe-core reports 0 WCAG A/AA violations and Lighthouse accessibility scores 100.
Mapping and commands: [documentation/testing.md](documentation/testing.md).

## Project structure

```
backend/        ASP.NET Core solution: Api, Application, Domain, Infrastructure, Tests (+ Dockerfile, .http file)
frontend/       Angular 19 app employee-management-ui (+ Dockerfile, nginx config)
database/       migrations/ (EF Core idempotent script) and seed-data/ (demo data + seeding rules)
documentation/  architecture, database schema, API guide, installation, user guide, security, testing,
                diagrams/ (Mermaid + SVG/PNG), screenshots/
scripts/        setup.ps1 / setup.sh (secrets + demo logins), export-diagrams.ps1 / .sh
.github/        CI workflow (backend, frontend, Docker smoke test), Dependabot, PR template
docker-compose.yml, .env.example
```

## Known limitations & future work

- **Framework support:** Angular 19 (ended May 2026) and .NET 9 (ended November 2026) are kept because the spec
  recommends them. Upgrade path: .NET 10 LTS (target framework + package updates) and the current Angular LTS
  (`ng update`, Material M3 is already in use). Known Angular 19 advisories only affect SSR/hydration/i18n, which are not
  used (D-31).
- **Out of scope by decision:** i18n/RTL layouts (Arabic names are fully supported), email delivery (the temporary
  password is shown once to the admin), overnight shifts, multiple time zones per company, an approval workflow for
  identity changes, PWA/offline mode.
- **Scale-out:** rate limits and the 60-second active-user cache are in memory per instance, and signatures are on a
  local volume; several API instances would need a distributed cache and shared blob storage.
- **Docker demo** runs over HTTP on `localhost` (Safari rejects the `Secure` cookie there); production deployments must
  use HTTPS, which the startup guards enforce.
- **Corrections** are admin-only; employees cannot request one from the UI.
- **Account lockout** (5 failures → 15 minutes, spec §9) applies to every account, including `admin`. Someone who knows
  a user name can keep that account locked; the next step would be per-account + per-IP throttling with progressive
  delays and an alert, plus a documented break-glass unlock for the last admin.
- **Data retention:** expired refresh tokens and audit entries are kept; a production deployment would add a scheduled
  purge/archive job.
- **Search in the URL:** the employee list keeps its search term in the address bar (shareable, Back/Forward-friendly),
  so a National ID typed into search stays in that admin's browser history. The nginx access log deliberately omits
  query strings, so it never reaches server logs.

## Documentation

| Document | Contents |
|---|---|
| [Installation, configuration & deployment](documentation/installation-guide.md) | Docker, local development, configuration reference, IIS, production checklist |
| [Architecture](documentation/architecture.md) | context, containers, layers, request flow, sequences |
| [Database schema](documentation/database-schema.md) | ERD, tables, indexes, constraints |
| [API guide](documentation/api-guide.md) | conventions, auth flow, endpoint/role matrix, error codes, curl examples |
| [User guide](documentation/user-guide.md) | admin and employee screens with screenshots |
| [Security](documentation/security.md) | security controls with code and test evidence |
| [Testing](documentation/testing.md) | commands and spec-bullet → test mapping |
| [Migrations](database/migrations/README.md) · [Seed data](database/seed-data/README.md) | schema script, seeding and credential policy |

**Demo video:** the link is added with the submission.
