# Security summary

Every control from spec §9 "Minimum Security Controls" is implemented in the API (the browser is never trusted) and
backed by a test. Paths are relative to the repository root; test names are in
`backend/EmployeeManagement.Tests` unless marked *(Angular)*.

## Controls and evidence

| # | Spec control | Implementation | Evidence |
|---|---|---|---|
| S1 | Hash passwords through ASP.NET Core Identity | Identity v3 hasher (PBKDF2). Policy: ≥ 8 characters with upper, lower, digit and symbol. Temporary passwords: 14 random characters from `RandomNumberGenerator`, all four classes, returned once and never stored or logged | `Infrastructure/Identity/IdentityService.cs` · `LoginTests.Login_AsSeededAdmin_…`, `TemporaryPasswordGeneratorTests` |
| S2 | Short-lived JWT + refresh rotation | 15-minute HS256 access token (`JsonWebTokenHandler`); 7-day refresh token in an `HttpOnly; Secure; SameSite=Strict; Path=/api/auth` cookie, stored as SHA-256, rotated on every use; reusing a rotated token revokes the whole family | `Identity/JwtTokenService.cs`, `Identity/RefreshTokenService.cs`, `Api/Infrastructure/RefreshTokenCookie.cs` · `SessionTests.Refresh_WithValidCookie_RotatesTheCookieAndRevokesTheOldToken`, `SessionTests.Refresh_WithAnAlreadyRotatedToken_RevokesTheWholeFamily`, `SessionTests.AccessToken_After16Minutes_IsRejected` |
| S3 | Validate role claims at API endpoints | Fallback policy = authenticated (deny by default); `AdminOnly` and `EmployeeSelfService` policies on every controller; `[AllowAnonymous]` only on login, refresh, logout and health | `Api/Infrastructure/AuthorizationPolicies.cs`, `AuthSetup.cs` · `EmployeeAccessTests.EveryEmployeesRoute_AsEmployee_Returns403`, `EmployeeAccessTests.EveryEmployeesRoute_Anonymous_Returns401`, `AttendanceAdminApiTests.AdminAttendanceRoutes_AsEmployee_Return403` |
| S4 | HTTPS + restricted CORS | HTTPS redirection + HSTS when `Security:EnforceHttps` (required in Production by a startup guard); CORS allowlist from configuration (empty by default: the SPA is same-origin behind nginx) | `Api/Infrastructure/SecuritySetup.cs`, `StartupGuards.cs` · `StartupGuardsTests` |
| S5 | Rate-limit login and check-in | Built-in rate limiter: login 5/min per IP, check-in/out 10/min per user; 429 ProblemDetails with `Retry-After`. Behind nginx the real client IP is used (`Security:KnownProxies`) | `Api/Infrastructure/RateLimiting.cs` · `PlatformTests.Login_SixthAttemptWithinAMinute_Returns429WithRetryAfter` |
| S6 | Lock accounts after repeated failures | Identity lockout: 5 attempts → 15 minutes; an admin password reset unlocks | `LoginTests.Login_AfterFiveWrongPasswords_LocksTheAccountEvenForTheRightPassword` |
| S7 | Validate signature type, content, extension and size | Extension + content type + magic bytes, full SkiaSharp decode, ≤ 2000×2000 px checked before decoding, ≤ 1 MB (`RequestSizeLimit` → 413), **re-encoded to PNG** (drops metadata and appended payloads) | `Files/SkiaImageProcessor.cs` · `SignatureFileTests.TextFileRenamedToPng_IsRejected`, `…CorruptPng_IsRejected`, `…ImageOverPixelLimit_IsRejectedBeforeDecoding`, `…PolyglotPng_LosesTheAppendedPayloadWhenReEncoded`, `SignatureApiTests.Upload_OverOneMegabyte_Returns413` |
| S8 | Random server-side file names | `{guid:N}.png`, stored outside the web root; every key is checked against `^[a-f0-9]{32}\.png$` before touching the disk (no path traversal); files are served only through authorized endpoints with `no-store` | `Files/LocalFileStorage.cs` · `SignatureFileTests.StorageKey_OnlyRandomPngNamesAreAccepted` |
| S9 | Mask National IDs in UI and logs | DTOs expose `maskedNationalId` (`••••••••1234`); the full value only in the admin edit form; the audit trail stores masked values; request bodies are never logged; SQL unique-violation messages (which contain the value) are reduced to the index name | `Domain/Shared/NationalIdMasker.cs`, `Interceptors/AuditTrailInterceptor.cs`, `Interceptors/DbExceptionTranslationInterceptor.cs` · **`LogLeakTests.EmployeeLifecycle_NeverWritesTheRawNationalIdToTheLogs`**, `AuditTrailTests.CreateEmployee_WritesCreatedRowWithMaskedNationalIdUserAndIp` |
| S10 | Parameterized data access through EF Core | No raw SQL anywhere; sorting uses whitelisted expression maps (unknown keys → 400) | `EmployeeListTests.Sort_ByNonWhitelistedField_Returns400`, `AttendanceRulesTests.HistorySort_EveryWhitelistedKey_HasAnOrderingExpression` |
| S11 | Audit sensitive actions | Interceptor + explicit audit scope: create, profile changes, delete, deactivate/activate, role change, password reset, signature change/removal, attendance correction; user, IP and time on every row | `AuditTrailTests` (7 tests), `AttendanceAdminApiTests.Correction_RecomputesMinutesAndStatusAndIsAudited`, `EmployeesApiTests.Delete_HidesTheEmployeeKeepsAttendanceBlocksLoginAndIsAudited` |
| S12 | Validate date/time policies at the server | `TimeProvider` + business time zone; the client never sends a time; window and late rules in the domain `CheckInPolicy` | `CheckInPolicyTests` (boundaries 07:29:59 → 09:00:01), `BusinessClockTests.Now_At2000Utc_IsMidnightOfTheNextBusinessDayInDubai`, `SelfServiceRouteTests.CheckInAndOut_AcceptNothingButCancellation` |
| S13 | Production secrets in environment variables or Key Vault | Nothing secret in git or `appsettings*.json`; user-secrets (development), `.env` from `scripts/setup` (Docker), environment variables or Azure Key Vault (`KeyVault:Uri`, `DefaultAzureCredential`) in Production; startup guards refuse weak or missing secrets and demo features in Production | `Api/Infrastructure/StartupGuards.cs` · `StartupGuardsTests` |
| S14 | No long-lived tokens in localStorage | Access token in a signal in memory; refresh token only in the HttpOnly cookie; nothing auth-related in Web Storage | `frontend/…/core/auth/auth.service.ts` · *(Angular)* `AuthService AuthFlows_NeverTouchWebStorage` |

## Additional protections

| Area | Implementation | Evidence |
|---|---|---|
| Security headers | API: `X-Content-Type-Options`, `X-Frame-Options: DENY`, `Referrer-Policy: no-referrer`, `Permissions-Policy`. nginx adds a strict CSP for the SPA (`script-src 'self'`, `frame-ancestors 'none'`, `object-src 'none'`) | `SecuritySetup.cs`, [`nginx/security-headers.conf`](../frontend/employee-management-ui/nginx/security-headers.conf) · `PlatformTests.SecurityHeaders_ArePresentOnSuccessAndErrorResponses`, CI `compose-smoke` |
| IDOR prevention | `/api/me/*` and check-in/out take the employee ID from the JWT only; no route/body parameter exists | `SelfServiceRouteTests.MeControllerActions_AcceptNoIdParameter`, `CheckInApiTests.MeEndpoints_IgnoreAnyEmployeeIdInTheRequest`, `EmployeeAccessTests.Employee_SeesOnlyTheirOwnProfile_AndCannotReadAnotherEmployee` |
| Duplicate check-ins under load | Unique index `UX_Attendance_Employee_Date` as the final defense | `CheckInApiTests.ConcurrentCheckIns_20AtOnce_GiveExactlyOne201And19Conflicts` |
| Optimistic concurrency | `rowversion` on employees and attendance | `EmployeesApiTests.Update_WithStaleRowVersion_Returns409ConcurrencyConflict` |
| Session revocation | Deactivate, delete, password reset and role change revoke refresh tokens; a deactivated user's access token stops working within 60 s | `SessionTests.DeactivatedUser_TokenStopsWorkingWithinAMinute`, `EmployeesApiTests.ResetPassword_IssuesANewTemporaryPasswordAndSignsTheUserOut` |
| Account enumeration | Same 401 message for unknown users and wrong passwords; the inactive check runs **after** the password check | `LoginTests.Login_WithUnknownUser_ReturnsTheSameGenericError`, `LoginTests.Login_WithWrongPasswordForAnInactiveAccount_DoesNotRevealThatItIsInactive` |
| Lock-out protection | An admin cannot delete or deactivate themself, and the last active admin cannot be demoted, deactivated or deleted | `EmployeesApiTests.Admin_CannotDeleteOrDeactivateThemself`, `EmployeesApiTests.LastActiveAdmin_CannotBeDemotedDeactivatedOrDeleted` |
| No error leakage | Generic 500 ProblemDetails outside Development; details only in the log under the trace ID | `PlatformTests.UnhandledException_Returns500ProblemWithoutInternalDetails` |
| CSV injection | Cells starting with `= + - @ tab CR` are prefixed with `'` in exports | `ExportTests.Csv_PrefixesFormulaLikeCellsSoSpreadsheetsTreatThemAsText` |
| Password-change gate | While a temporary password is in use, only the auth endpoints work | `SessionTests.TemporaryPassword_BlocksEverythingButAuthUntilChanged` |
| Containers | API runs as the non-root `app` user; nginx is the unprivileged image; only nginx publishes a port to the host (plus SQL for SSMS in the demo) | `backend/EmployeeManagement.Api/Dockerfile`, `docker-compose.yml` |
| Dependency hygiene | Dependabot (NuGet, npm, Actions); CI fails on vulnerable NuGet packages and on any high/critical npm advisory outside the reviewed allowlist | `.github/workflows/ci.yml`, `frontend/employee-management-ui/audit-allowlist.json` |

## Known residual risks

- **Angular 19 advisories (D-31):** Angular 19 is out of vendor support; `npm audit` lists 7 high advisories that are
  fixed only in Angular 20+/21+. All of them need server-side rendering, hydration, i18n with untrusted translations or
  `HttpTransferCache`, which this client-only SPA does not use. CI accepts exactly these (with reasons in
  `audit-allowlist.json`) and fails on anything new. The upgrade path is in the README's Known limitations.
- **.NET 9 support** ended in November 2026; the upgrade to .NET 10 LTS is a target-framework change plus package
  updates (see Known limitations).
- The Docker demo runs on HTTP on `localhost` only; Production requires HTTPS (enforced by a startup guard).
