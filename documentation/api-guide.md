# API guide

Base path `/api`. The interactive Swagger UI is available in Development (`https://localhost:7080/swagger`) and in the
Docker demo (`http://localhost:8080/swagger`); it is not exposed in Production. Every request in this guide is also in
[`backend/EmployeeManagement.Api/EmployeeManagement.Api.http`](../backend/EmployeeManagement.Api/EmployeeManagement.Api.http).

## Conventions

| Topic | Rule |
|---|---|
| Format | JSON, camelCase; enums as strings |
| Dates | date-only values are `yyyy-MM-dd`; UTC timestamps are ISO-8601 with `Z`; local display times are `HH:mm` in the business time zone (e.g. `checkInLocal: "08:02"`), so the browser's time zone never matters |
| Paging | `page` (1-based, default 1), `pageSize` (default 10, max 100, larger values are clamped); response `{ items, page, pageSize, totalCount, totalPages }` |
| Sorting | `sortBy` from a per-endpoint **whitelist** (anything else → 400) and `sortDirection=asc|desc`; every sort ends with an ID tie-breaker, so pages are stable |
| Concurrency | `PUT` bodies carry the `rowVersion` (base64) you read; a stale value → 409 |
| Errors | RFC 9457 ProblemDetails with a stable `code` and a `traceId` (see below) |
| Self-service identity | `/api/me/*` and check-in/out take the employee ID **only from the JWT**; no route or body parameter exists for it |
| Time | Check-in/out never accept a time; the server's clock in `Attendance:TimeZoneId` (default `Asia/Dubai`) decides |

## Authentication flow

1. `POST /api/auth/login` with `{ "userNameOrEmail", "password" }` → `200 { accessToken, accessTokenExpiresAtUtc, user }`
   and an `ems_refresh` cookie (`HttpOnly; Secure; SameSite=Strict; Path=/api/auth`).
2. Send `Authorization: Bearer <accessToken>` on every other call. Access tokens live 15 minutes.
3. On a 401, call `POST /api/auth/refresh-token` (the cookie is sent automatically) → a new access token and a rotated
   cookie. Reusing an old refresh token revokes the whole session family.
4. `POST /api/auth/logout` revokes the session and clears the cookie.
5. Accounts created by an admin get a temporary password and `mustChangePassword: true`: until
   `POST /api/auth/change-password` succeeds, every other endpoint answers 403 `auth.password_change_required`.

Limits: login is rate-limited to 5 requests per minute per IP; check-in/out to 10 per minute per user (429 with
`Retry-After`). Five wrong passwords lock the account for 15 minutes.

## Endpoints and roles

| Method | Route | Access | Success | Notable errors |
|---|---|---|---|---|
| POST | `/api/auth/login` | anonymous | 200 `AuthResponse` + cookie | 400; 401 `auth.invalid_credentials` / `auth.locked_out`; 403 `account.inactive`; 429 |
| POST | `/api/auth/refresh-token` | refresh cookie | 200 `AuthResponse` + rotated cookie | 401 `auth.refresh_invalid` |
| POST | `/api/auth/logout` | refresh cookie | 204 | — |
| POST | `/api/auth/change-password` | signed in | 200 `AuthResponse` | 400 |
| GET | `/api/auth/me` | signed in | 200 `CurrentUser` | 401 |
| GET | `/api/employees` | Admin | 200 page of `EmployeeListItem` | 400 (bad sort) |
| GET | `/api/employees/{id}` | Admin | 200 `EmployeeDetails` | 404 |
| POST | `/api/employees` | Admin | 201 `{ employee, temporaryPassword }` | 400; 409 `employee.national_id_taken` / `employee.email_taken` |
| PUT | `/api/employees/{id}` | Admin | 200 `EmployeeDetails` | 400; 404; 409 `employee.concurrency_conflict` / unique / `employee.last_admin` |
| DELETE | `/api/employees/{id}` | Admin | 204 (soft delete) | 404; 409 `employee.cannot_modify_self` / `employee.last_admin` |
| PATCH | `/api/employees/{id}/status` | Admin | 200 `EmployeeDetails` | 409 self / last admin |
| POST | `/api/employees/{id}/reset-password` | Admin | 200 `{ temporaryPassword }` | 404 |
| POST | `/api/employees/{id}/signature` | Admin, multipart `file` | 200 `SignatureInfo` | 400 `signature.invalid_file`; 413 `signature.too_large` |
| GET / DELETE | `/api/employees/{id}/signature` | Admin | 200 `image/png` / 204 | 404 |
| GET | `/api/me/profile` | Employee self-service | 200 `MyProfile` | — |
| GET | `/api/me/attendance/today` | Employee self-service | 200 `TodayAttendance` | — |
| GET | `/api/me/attendance/weekly-summary?weekStart=` | Employee self-service | 200 `WeeklySummary` | — |
| GET | `/api/me/attendance?from&to&page&pageSize` | Employee self-service | 200 page of `AttendanceRecord` | — |
| GET / POST | `/api/me/signature` | Employee self-service | 200 `image/png` / 200 `SignatureInfo` | 404; 400; 413; 409 `signature.already_exists` |
| POST | `/api/attendance/check-in` | Employee self-service | 201 `{ message, record }` | 403 `account.inactive`; 422 `attendance.outside_window`; 409 `attendance.already_checked_in`; 429 |
| POST | `/api/attendance/check-out` | Employee self-service | 200 `{ message, record }` | 403; 409 `attendance.not_checked_in` / `attendance.already_checked_out` |
| GET | `/api/attendance/today`, `/api/attendance/daily?date=` | Admin | 200 page of `DailyAttendanceRow` | 400 (future date) |
| GET | `/api/attendance/history` | Admin | 200 page of `AttendanceRecord` | 400 |
| GET | `/api/attendance/weekly-summary` | Admin | 200 page of `EmployeeWeeklySummary` | — |
| GET | `/api/attendance/export?format=csv|xlsx&from&to…` | Admin | 200 file | 400 (range > 1 year, > 50,000 rows, missing range) |
| PUT | `/api/attendance/{id}` | Admin | 200 `AttendanceRecord` (corrected) | 400; 404; 409 |
| GET | `/api/dashboard/summary` | Admin | 200 `DashboardSummary` | — |
| GET | `/api/audit-logs` | Admin | 200 page of `AuditLogItem` | — |
| GET / PUT / DELETE | `/api/dev/clock` | Admin; **only when `DemoClock:Enabled`** | 200 `DemoClockResponse` | 404 elsewhere |
| GET | `/health/live`, `/health/ready` | anonymous | 200 / 503 | — |

"Employee self-service" means signed in **and** linked to an employee profile, so admins who have a profile can use it
too. Admin-only routes return 403 for employees and 401 without a token.

### Query parameters

| Endpoint | Filters | `sortBy` whitelist |
|---|---|---|
| `/api/employees` | `search` (name, number, email, phone; exact National ID), `status=active|inactive`, `role=Admin|Employee` | `employeeNumber`, `firstName`, `lastName` (default), `email`, `phoneNumber`, `dateOfBirth`, `createdAtUtc`, `isActive` |
| `/api/attendance/today`, `/daily` | `date` (≤ today), `status=Present|Late|NotCheckedIn|Absent|Off`, `search` | sorted by name |
| `/api/attendance/history`, `/export` | `from`, `to`, `employeeId`, `status=Present|Late`, `search` | `attendanceDate` (default, desc), `employeeNumber`, `employeeName`, `checkInAtUtc`, `workedMinutes`, `status` |
| `/api/attendance/weekly-summary` | `weekStart` (any date in the week), `search` | — |
| `/api/audit-logs` | `from`, `to`, `userId`, `entityName`, `action`, `search` (user name or record ID) | newest first |

## Error format

```json
{
  "type": "https://httpstatuses.io/409",
  "title": "Conflict",
  "status": 409,
  "detail": "You have already checked in today.",
  "code": "attendance.already_checked_in",
  "traceId": "00-4bf92f3577b34da6a3ce929d0e0e4736-00f067aa0ba902b7-01",
  "instance": "/api/attendance/check-in"
}
```

Validation errors (400) add `errors`, keyed by camelCase field name, e.g. `{ "nationalId": ["An employee with this National ID already exists."] }`.

| Status | When |
|---|---|
| 400 | validation (`errors` per field) |
| 401 | not signed in, invalid credentials, locked out, expired session |
| 403 | wrong role, inactive account, password change required |
| 404 | not found (includes soft-deleted employees) |
| 409 | uniqueness, duplicates, concurrency, signature already on file, last admin, self-protection |
| 413 | file too large |
| 422 | business rule (outside the check-in window) |
| 429 | rate limited (`Retry-After`) |
| 500 | unexpected; generic message only, details in the server log under the `traceId` |

## Error codes and messages

| Code | Status | Message |
|---|---|---|
| `attendance.already_checked_in` | 409 | **You have already checked in today.** (spec) |
| `attendance.outside_window` | 422 | **Check-in is allowed only between 7:30 AM and 9:00 AM.** (spec; built from the configured window) |
| `account.inactive` | 403 (401 on an existing token) | **Your account is inactive. Please contact the administrator.** (spec) |
| `attendance.not_checked_in` | 409 | You have not checked in today. |
| `attendance.already_checked_out` | 409 | You have already checked out today. |
| `attendance.not_found` | 404 | Attendance record not found. |
| `attendance.concurrency_conflict` | 409 | This attendance record was changed by someone else. Reload and try again. |
| `attendance.export_too_large` | 400 | The export is limited to 50,000 rows. Narrow the filters. |
| `employee.profile_missing` | 403 | Your account is not linked to an employee profile. |
| `auth.invalid_credentials` | 401 | Invalid username or password. |
| `auth.locked_out` | 401 | Too many failed attempts. Try again in 15 minutes. |
| `auth.refresh_invalid` | 401 | Your session has expired. Please sign in again. |
| `auth.password_change_required` | 403 | You must change your password before continuing. |
| `auth.unauthenticated` | 401 | Authentication is required to access this resource. |
| `auth.forbidden` | 403 | You do not have permission to perform this action. |
| `employee.not_found` | 404 | Employee not found. |
| `employee.national_id_taken` | 409 | An employee with this National ID already exists. |
| `employee.email_taken` | 409 | This email is already in use. |
| `employee.concurrency_conflict` | 409 | This employee was changed by someone else. Reload and try again. |
| `employee.last_admin` | 409 | At least one active administrator is required. |
| `employee.cannot_modify_self` | 409 | You cannot delete or deactivate your own account. |
| `employee.account_missing` | 409 | This employee has no user account. |
| `signature.invalid_file` | 400 | Signature must be a PNG or JPEG image. |
| `signature.too_large` | 413 | Signature must be 1 MB or smaller. |
| `signature.already_exists` | 409 | A signature is already on file. Contact the administrator to change it. |
| `signature.not_found` | 404 | No signature is on file. |
| `validation.failed` | 400 | One or more validation errors occurred. |
| `rate_limited` | 429 | Too many requests. Please wait and try again. |
| `server_error` | 500 | An unexpected error occurred. |

Success messages: check-in returns e.g. "Checked in successfully at 8:02 AM." (plus " You are marked late." after
08:30); check-out returns e.g. "Checked out at 5:04 PM. You worked 8h 59m today."

## Examples (curl)

Docker demo (`http://localhost:8080`); for local development use `https://localhost:7080` and add `-k` if the
development certificate is not trusted. The passwords come from `scripts/setup`.

```bash
BASE=http://localhost:8080

# Sign in as the admin and keep the access token
TOKEN=$(curl -s -X POST "$BASE/api/auth/login" -H 'Content-Type: application/json' \
  -d '{"userNameOrEmail":"admin","password":"<SEED_ADMIN_PASSWORD>"}' | jq -r .accessToken)

# Employees: page 1, sorted by last name, active only
curl -s "$BASE/api/employees?page=1&pageSize=10&sortBy=lastName&status=active" -H "Authorization: Bearer $TOKEN"

# Create an employee (the response contains the temporary password once)
curl -s -X POST "$BASE/api/employees" -H "Authorization: Bearer $TOKEN" -H 'Content-Type: application/json' -d '{
  "firstName":"Mariam","lastName":"Al Suwaidi","email":"mariam@example.com","phoneNumber":"050 123 4567",
  "nationalId":"784-1994-1234567-1","dateOfBirth":"1994-05-20","role":"Employee","isActive":true }'

# Dashboard KPIs
curl -s "$BASE/api/dashboard/summary" -H "Authorization: Bearer $TOKEN"

# Export November as CSV (the file name comes from Content-Disposition)
curl -s -OJ "$BASE/api/attendance/export?from=2026-11-01&to=2026-11-30&format=csv" -H "Authorization: Bearer $TOKEN"

# Demo clock (Development/Demo only): set 08:00 business time, then sign in again
curl -s -X PUT "$BASE/api/dev/clock" -H "Authorization: Bearer $TOKEN" -H 'Content-Type: application/json' -d '{"time":"08:00"}'

# As an employee: check in (no body, the server's clock decides)
EMP=$(curl -s -X POST "$BASE/api/auth/login" -H 'Content-Type: application/json' \
  -d '{"userNameOrEmail":"EMP-00002","password":"<SEED_DEMO_USER_PASSWORD>"}' | jq -r .accessToken)
curl -s -X POST "$BASE/api/attendance/check-in" -H "Authorization: Bearer $EMP"
curl -s -X POST "$BASE/api/attendance/check-in" -H "Authorization: Bearer $EMP"   # → 409 "You have already checked in today."
```
