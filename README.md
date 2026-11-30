# Employee Management & Attendance System

<!-- CI badge is added once the GitHub repository exists. -->

Admin-managed employee records with secure, time-window-enforced daily check-in and weekly hour summaries.
ASP.NET Core 9 · EF Core 9 · SQL Server · Angular 19 · Angular Material 19.

> **Status:** under construction. Sections below are filled in as each phase lands.

## Screenshots

_Added in the final QA phase._

## Features by role

_To be written._

## Tech stack

| Layer | Technology |
|---|---|
| Backend | ASP.NET Core 9 Web API, EF Core 9, ASP.NET Core Identity + JWT, FluentValidation, Serilog, Swagger |
| Frontend | Angular 19 (standalone, signals), Angular Material 19, reactive forms |
| Database | SQL Server (LocalDB for local development) |
| Tests | xUnit, Moq, FluentAssertions 7, Jasmine/Karma |
| Delivery | Docker Compose (primary), IIS (alternative), GitHub Actions CI |

## Quick start

### Docker

_To be written._

### Local development

_To be written._

## Demo accounts

_To be written._ Credentials are generated locally by `scripts/setup`; none are committed.

## Architecture

See [documentation/architecture.md](documentation/architecture.md).

## Assumptions & decisions

_To be written._

## Spec gaps found & resolved

_To be written._

## Requirements traceability matrix

_To be written._

## Security

See [documentation/security.md](documentation/security.md).

## Testing

See [documentation/testing.md](documentation/testing.md).

```bash
dotnet test backend/EmployeeManagement.sln                                    # all tests (LocalDB or EMS_TEST_SQL)
dotnet test backend/EmployeeManagement.sln --filter "Category!=Integration"   # unit tests only
npm --prefix frontend/employee-management-ui run test:ci                      # Angular unit tests
```

## Project structure

```
backend/      ASP.NET Core solution (Api, Application, Domain, Infrastructure, Tests)
frontend/     Angular 19 application (employee-management-ui)
database/     migrations/ (idempotent SQL script) and seed-data/
documentation/ architecture, database schema, API, installation, user, security and testing guides
scripts/      setup and helper scripts
```

## Known limitations & future work

_To be written._

## Demo video

_Link added at submission._
