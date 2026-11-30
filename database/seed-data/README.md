# Seed data

## How seeding works

`DbInitializer` (`backend/EmployeeManagement.Infrastructure/Persistence/Seeding/`) runs at startup when
`Database:SeedOnStartup=true` (the default). Every step checks before it writes, so running it again changes nothing:

1. Roles `Admin` and `Employee`.
2. The administrator account `admin` (email `Seed:AdminEmail`), linked to its own employee profile (`EMP-00001` on a new
   database), so the admin can also check in.
3. **Demo data**, only when `Seed:DemoData=true` (Development and the Docker demo): the employees in `demo-data.json` with
   user accounts (user name = employee number), plus generated attendance.

Seed rows are setup, not user actions, so they are not written to the audit log.

## Credential policy

No credentials are committed. The seed passwords come from configuration only:

| Setting | Local development | Docker | Production |
|---|---|---|---|
| `Seed:AdminPassword` | user-secrets | `.env` | environment variable or Azure Key Vault |
| `Seed:DemoUserPassword` | user-secrets | `.env` | not used (no demo data) |

Startup fails with a clear message when a required password is missing. `scripts/setup` generates random values and prints
the demo logins. The admin must change the password at first login unless `Seed:AdminMustChangePassword=false`
(Development convenience only).

## Demo data (`demo-data.json`)

- 12 employees with Arabic and English names; one of them is **inactive** (to demo the inactive-account message).
- No signatures, so the employee signature upload can be demonstrated.
- Attendance for the past three weeks plus the current week up to yesterday: working days only, mostly on time, about 15%
  late, about 10% absent and a few missing check-outs. Generation is deterministic (`randomSeed`).
- **No records for today**, so the demo can check in.

The file is copied next to the API binaries (`SeedData/demo-data.json`); `Seed:DemoDataPath` can point elsewhere.
