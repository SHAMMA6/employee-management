# Database schema

SQL Server, created by EF Core 9 migrations (`backend/EmployeeManagement.Infrastructure/Persistence/Migrations`) and
also available as an idempotent script: [`database/migrations/ems-schema.sql`](../database/migrations/ems-schema.sql).
The spec's table and column names are kept; additions are marked **(+)** with the reason.

## Entity relationship diagram

![Entity relationship diagram](diagrams/erd.svg)

Source: [`diagrams/erd.mmd`](diagrams/erd.mmd) (PNG: [`diagrams/erd.png`](diagrams/erd.png)).

## Tables

All `*AtUtc` columns are `datetime2` in UTC; enums are stored as strings; keys are `uniqueidentifier` except the audit log.

### Users (ASP.NET Core Identity)

Identity tables are renamed to `Users`, `Roles`, `UserRoles`, `UserClaims`, `UserLogins`, `UserTokens`, `RoleClaims`.

| Column | Type | Notes |
|---|---|---|
| `Id` | uniqueidentifier PK | spec `UserId` |
| `UserName` / `NormalizedUserName` | nvarchar | the employee number (e.g. `EMP-00012`) or `admin`; unique |
| `Email` / `NormalizedEmail` | nvarchar(256) | unique (`UX_Users_NormalizedEmail`); login accepts email or user name |
| `PasswordHash` | nvarchar | Identity v3 hasher (PBKDF2); never plaintext |
| `LockoutEnd`, `LockoutEnabled`, `AccessFailedCount` | | 5 failures → 15 minutes lockout |
| `EmployeeId` | uniqueidentifier NULL FK | link to the employee profile; unique when set (`UX_Users_EmployeeId`) |
| `IsActive` | bit | mirrors the employee status; inactive users cannot sign in |
| `MustChangePassword` **(+)** | bit | set for admin-issued temporary passwords |
| `CreatedAtUtc`, `LastLoginAtUtc` | datetime2 | |

`Roles` holds `Admin` and `Employee` (spec `RoleId`/`RoleName` = `Id`/`Name`); `UserRoles(UserId, RoleId)` links them.

### Employees

| Column | Type | Notes |
|---|---|---|
| `EmployeeId` | uniqueidentifier PK | |
| `EmployeeNumber` | nvarchar(20) | `EMP-#####` from the `EmployeeNumberSequence` sequence (safe under concurrency); unique; immutable |
| `FirstName`, `LastName` | nvarchar(50) | 2–50 characters, Unicode letters (Arabic included) |
| `PhoneNumber` | nvarchar(20) | normalized to E.164 (`+971501234567`) |
| `NationalId` | nvarchar(20) | normalized (no spaces/hyphens, upper case); unique; masked everywhere except the admin edit form |
| `DateOfBirth` | date | age is computed, never stored |
| `SignaturePath` | nvarchar(260) NULL | random storage key (`{guid}.png`), never a full path |
| `IsActive` | bit | |
| `IsDeleted`, `DeletedAtUtc`, `DeletedByUserId` **(+)** | | soft delete (D-07): hidden everywhere, history kept |
| `CreatedAtUtc`, `CreatedByUserId`, `UpdatedAtUtc`, `UpdatedByUserId` | | stamped by an interceptor; plain columns without FKs (avoids a Users ↔ Employees cascade cycle) |
| `RowVersion` | rowversion | optimistic concurrency (stale update → 409) |

A global query filter hides soft-deleted employees.

### AttendanceRecords

| Column | Type | Notes |
|---|---|---|
| `AttendanceId` | uniqueidentifier PK | |
| `EmployeeId` | uniqueidentifier FK → Employees (restrict) | |
| `AttendanceDate` | date | the **business-local** date (Asia/Dubai by default) |
| `CheckInAtUtc` | datetime2 | server time |
| `CheckOutAtUtc` | datetime2 NULL | |
| `WorkedMinutes` | int NULL | whole minutes between check-in and check-out |
| `Status` | nvarchar(20) | `Present` or `Late` (after 08:30:00) |
| `CorrectedByUserId`, `CorrectionReason` **(+)** | NULL | admin corrections (audited) |
| `CreatedAtUtc`, `UpdatedAtUtc` | datetime2 | |
| `RowVersion` | rowversion | |

### RefreshTokens (+)

The spec requires refresh-token rotation but has no table for it.

| Column | Notes |
|---|---|
| `Id` PK, `UserId` FK → Users (cascade) | |
| `TokenHash` | SHA-256 of the token (the token itself is never stored); unique |
| `FamilyId` | every rotation stays in the family; reusing a rotated token revokes the whole family |
| `CreatedAtUtc`, `ExpiresAtUtc`, `RevokedAtUtc`, `RevokedReason`, `ReplacedByTokenId`, `CreatedByIp` | |

### AuditLogs

| Column | Notes |
|---|---|
| `AuditLogId` | bigint identity PK |
| `UserId` | who did it; **no FK**, so the audit trail outlives deleted users |
| `Action` | `Created`, `Updated`, `Deleted`, `Activated`, `Deactivated`, `RoleChanged`, `PasswordReset`, `SignatureChanged`, `SignatureRemoved`, `AttendanceCorrected` |
| `EntityName`, `EntityId` | e.g. `Employee` + its ID |
| `OldValues`, `NewValues` | JSON of the changed fields; National IDs are masked before they are written |
| `IpAddress`, `CreatedAtUtc` | |

## Indexes and constraints

| Name | Definition | Purpose |
|---|---|---|
| `UX_Attendance_Employee_Date` | unique (`EmployeeId`, `AttendanceDate`) | **the spec's index**: one check-in per employee per business date, the final defense against concurrent duplicates |
| `UX_Employees_NationalId` | unique (`NationalId`) | National ID uniqueness (deleted employees keep theirs reserved) |
| `UX_Employees_EmployeeNumber` | unique (`EmployeeNumber`) | |
| `UX_Users_NormalizedEmail` | unique (`NormalizedEmail`) | one account per email |
| `UX_Users_EmployeeId` | unique (`EmployeeId`) where not null | one account per employee |
| `UX_RefreshTokens_TokenHash` | unique (`TokenHash`) | token lookup |
| `IX_Employees_LastName_FirstName` | (`LastName`, `FirstName`) | default list sort |
| `IX_Employees_IsDeleted_IsActive` | (`IsDeleted`, `IsActive`) | active-employee filters |
| `IX_Attendance_AttendanceDate` | (`AttendanceDate`) include status/minutes | daily board, history, dashboard |
| `IX_RefreshTokens_FamilyId`, `IX_RefreshTokens_UserId` | | family revocation, sign-out |
| `IX_AuditLogs_CreatedAtUtc`, `IX_AuditLogs_EntityName_EntityId` | | audit log filters |
| `CK_Employees_DateOfBirth` | `DateOfBirth >= '1900-01-01' AND DateOfBirth <= today (UTC)` | |
| `CK_Attendance_CheckOutAfterCheckIn` | `CheckOutAtUtc IS NULL OR CheckOutAtUtc > CheckInAtUtc` | |
| `CK_Attendance_WorkedMinutes` | `WorkedMinutes IS NULL OR WorkedMinutes BETWEEN 0 AND 1440` | |
| `CK_Attendance_CheckOutConsistency` | check-out time and minutes are both null or both set | |
| `CK_Attendance_Status` | `Status IN ('Present', 'Late')` | |

Unique violations (SQL errors 2601/2627) are translated into a typed exception that keeps only the index name, so the
duplicate value (for example a National ID) never reaches the logs.

## Seed data

See [`database/seed-data/README.md`](../database/seed-data/README.md): roles, the admin account and, in Development and
the Docker demo only, 12 demo employees with three weeks of attendance and no records for today.
