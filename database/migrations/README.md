# Database migrations

EF Core migrations live in `backend/EmployeeManagement.Infrastructure/Persistence/Migrations/`.
`ems-schema.sql` in this folder is the same schema as an **idempotent SQL script** (safe to run more than once), for DBAs
and IIS deployments where the app should not change the schema itself.

## What the schema contains

- ASP.NET Core Identity tables renamed to `Users`, `Roles`, `UserRoles`, `UserClaims`, `UserLogins`, `UserTokens`, `RoleClaims`.
- `Employees`, `AttendanceRecords`, `AuditLogs`, `RefreshTokens`, and the `EmployeeNumberSequence` sequence (`EMP-00001`, …).
- The spec's unique index `UX_Attendance_Employee_Date` (one check-in per employee per business date), unique National ID and
  employee number, and check constraints on dates, worked minutes and status.

## Apply migrations

| Option | How |
|---|---|
| Automatically at startup | `Database:ApplyMigrationsOnStartup=true` (on in Development and in Docker) |
| EF Core CLI (local) | `dotnet tool restore` then, from `backend/`: `dotnet ef database update --project EmployeeManagement.Infrastructure --startup-project EmployeeManagement.Api` |
| SQL script | Run `ems-schema.sql` with SSMS or `sqlcmd -i ems-schema.sql` against the target database |

## Regenerate the script after adding a migration

From `backend/`:

```bash
dotnet tool restore
dotnet ef migrations add <Name> --project EmployeeManagement.Infrastructure --startup-project EmployeeManagement.Api --output-dir Persistence/Migrations
dotnet ef migrations script --idempotent --project EmployeeManagement.Infrastructure --startup-project EmployeeManagement.Api --output ../database/migrations/ems-schema.sql
```
