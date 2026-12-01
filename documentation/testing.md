# Testing

| Suite | Framework | Where | Count |
|---|---|---|---|
| Backend unit tests | xUnit, Moq, FluentAssertions 7, `FakeTimeProvider` | `backend/EmployeeManagement.Tests/Unit` | see `dotnet test` output |
| Backend integration tests | `WebApplicationFactory` + **real SQL Server** (LocalDB or `EMS_TEST_SQL`), Respawn | `backend/EmployeeManagement.Tests/Integration` (`[Trait("Category","Integration")]`) | |
| Frontend unit tests | Jasmine + Karma (headless Chrome), `HttpTestingController` | `frontend/employee-management-ui/src/**/*.spec.ts` | 185 |
| Docker smoke test | GitHub Actions `compose-smoke` job | `.github/workflows/ci.yml` | stack up → health → login → protected call → SPA headers → no query strings in the nginx log |

Integration tests never use the EF Core InMemory provider: it does not enforce unique indexes, and the concurrency and
uniqueness tests depend on SQL Server doing exactly that. The fixture creates a throwaway database
(`EMS_Tests_<guid>`), migrates it once, resets it with Respawn between tests (re-seeding roles + admin) and drops it at
the end. Time-dependent tests replace `TimeProvider` with a fake clock, so they pass at any hour.

## Final QA (30 November 2026)

Run against the real API on LocalDB in headless Chrome, driven through the Chrome DevTools protocol:

| Check | Result |
|---|---|
| Demo script rehearsal (24 checks: admin login, create with validation and duplicate National ID, search/filter/sort/paging, edit, delete confirmation, temporary-password login with forced change, check-in 08:00, duplicate, 09:15 window message, fake signature rejected, drawn signature saved, history, daily board, Excel export, weekly summary, audit diff, mobile navigation) | all passed, no console errors |
| Every screen of both roles at 375, 768 and 1440 px | no horizontal scrolling |
| axe-core 4.10 (WCAG 2.0/2.1 A and AA) on every screen at 375 and 1440 px, light and dark | 0 violations (after fixing two findings: a focusable `aria-hidden` hint icon and 4.45:1 chip text contrast) |
| Lighthouse accessibility: sign-in, admin dashboard, employee dashboard | 100 / 100 / 100 |
| Fresh clone from GitHub → `scripts/setup` → build → tests → API on a brand-new LocalDB database | 0 warnings, 360/360 tests, database migrated and seeded on first start, admin sign-in works |
| Docker Compose stack on a clean machine (CI `compose-smoke`) | green |
| Secrets audit | no generated secret, `.env` or `App_Data` file in the git history |

## Commands

```bash
# Backend (from the repository root)
dotnet build backend/EmployeeManagement.sln -warnaserror                       # zero warnings
dotnet test backend/EmployeeManagement.sln                                     # unit + integration (LocalDB)
dotnet test backend/EmployeeManagement.sln --filter "Category!=Integration"    # unit only, no database needed
EMS_TEST_SQL="Server=localhost,1433;User Id=sa;Password=…;TrustServerCertificate=True" \
  dotnet test backend/EmployeeManagement.sln                                   # against another SQL Server (CI does this)

# Frontend
cd frontend/employee-management-ui
npm ci
npm run lint            # angular-eslint
npm run format:check    # prettier
npm run test:ci         # Jasmine/Karma in headless Chrome, with coverage (coverage/)
npm run build           # production build (budgets enforced)
npm run audit:prod      # fails on any high/critical advisory outside audit-allowlist.json

# Whole stack in Docker (what the CI smoke job does)
./scripts/setup.sh --docker-only && docker compose up -d --build
curl -fsS http://localhost:8080/health/ready
```

CI runs all of the above on every push and pull request: backend (with a SQL Server service container), frontend
(lint, format, tests, build, audit) and the Docker Compose smoke test.

## Spec test bullets and their tests

### Unit tests (spec §12)

| Spec bullet | Tests |
|---|---|
| Check-in before 7:30 AM is rejected | `CheckInPolicyTests.CheckIn_At072959_IsRejectedOutsideWindow`, `AttendanceServiceTests.CheckIn_At072959_IsRejectedWithTheWindowMessage` |
| Check-in at 7:30 AM is accepted | `CheckInPolicyTests.CheckIn_At0730_IsAcceptedAsPresent`, `AttendanceServiceTests.CheckIn_At0730_IsAcceptedAsPresent` |
| The 9:00 AM boundary follows the approved rule (inclusive, D-02) | `CheckInPolicyTests.CheckIn_At0900_IsAcceptedBecauseTheWindowEndIsInclusive`, `…CheckIn_At0900Point900_IsAcceptedAtSecondPrecision`, `…CheckIn_At090001_IsRejectedOutsideWindow`, `AttendanceServiceTests.CheckIn_At0900_IsAcceptedBecauseTheEndIsInclusiveAtSecondPrecision` |
| Check-in after 9:00 AM is rejected | `CheckInPolicyTests.CheckIn_At0915_IsRejectedOutsideWindow`, `AttendanceServiceTests.CheckIn_At0915_IsRejectedWithTheWindowMessage` (exact text) |
| Duplicate check-in is rejected | `CheckInPolicyTests.CheckIn_WhenAlreadyCheckedIn_IsRejectedAsDuplicate`, `AttendanceServiceTests.CheckIn_WhenARecordAlreadyExists_IsRejectedAsDuplicate`, `…CheckIn_WhenTheUniqueIndexRejectsTheInsert_IsReportedAsDuplicate` |
| Inactive employees cannot check in | `CheckInPolicyTests.CheckIn_WhenAccountInactive_IsRejectedBeforeAnyOtherRule`, `AttendanceServiceTests.CheckIn_WhenEmployeeIsInactive_IsRejectedEvenInsideTheWindow`, `…CheckIn_WhenEmployeeWasDeleted_IsRejectedAsInactive` |
| Employees cannot retrieve another employee's data | `AttendanceServiceTests.CheckIn_UsesOnlyTheEmployeeIdFromTheCurrentUser`, `SelfServiceRouteTests.MeControllerActions_AcceptNoIdParameter`, `SelfServiceRouteTests.CheckInAndOut_AcceptNothingButCancellation` |
| Weekly worked minutes are calculated correctly | `AttendanceRulesTests.WeeklySummary_MondayStart_SumsCompletedDaysAndExcludesMissingCheckOuts`, `…WeeklySummary_SundayStart_IncludesTheSundayRecord`, `WeekCalculatorTests` (4), `AttendanceRecordTests` |
| Invalid signature files are rejected | `SignatureFileTests.TextFileRenamedToPng_IsRejected`, `…CorruptPng_IsRejected`, `…Gif_IsRejected`, `…ImageOverPixelLimit_IsRejectedBeforeDecoding`, `…PolyglotPng_LosesTheAppendedPayloadWhenReEncoded` |

### Integration tests (spec §12)

| Spec bullet | Tests |
|---|---|
| Login returns a valid token or secure cookie | `LoginTests.Login_AsSeededAdmin_ReturnsValidTokenAndSecureHttpOnlyRefreshCookie` (JWT claims; `HttpOnly`, `Secure`, `SameSite=Strict`, `Path=/api/auth`) |
| Admin endpoints reject Employee-role users | `EmployeeAccessTests.EveryEmployeesRoute_AsEmployee_Returns403`, `…EveryEmployeesRoute_Anonymous_Returns401`, `AttendanceAdminApiTests.AdminAttendanceRoutes_AsEmployee_Return403`, `AttendanceAdminApiTests.AuditLogs_AreAdminOnlyAndShowMaskedFieldChanges` |
| Employee creation enforces unique National ID | `EmployeesApiTests.Create_WithExistingNationalIdInAnyFormat_Returns409OnTheField`, `EmployeePersistenceTests` |
| The database prevents concurrent duplicate check-ins | **`CheckInApiTests.ConcurrentCheckIns_20AtOnce_GiveExactlyOne201And19Conflicts`**, `AttendancePersistenceTests.ConcurrentCheckIns_SameEmployeeSameDate_StoreExactlyOneRow`, `…SaveAttendance_SameEmployeeSameDate_IsRejectedByTheSpecIndex` |
| Deletion/deactivation follows the agreed policy | `EmployeesApiTests.Delete_HidesTheEmployeeKeepsAttendanceBlocksLoginAndIsAudited`, `…DeactivateThenActivate_TogglesLoginAccess`, `CheckInApiTests.CheckIn_WhenTheEmployeeIsInactive_Returns403WithTheExactText` |
| Pagination and sorting return stable, consistent results | **`EmployeeListTests.Paging_25EmployeesWithTheSameLastName_HasNoDuplicatesOrGapsAndIsRepeatable`**, `…Sort_ByEachWhitelistedField_Works`, `…Sort_ByNonWhitelistedField_Returns400`, `AttendanceAdminApiTests.History_FiltersSortsAndPagesStably` |

### Acceptance scenarios (spec §12)

| Scenario | Expected | Automated by |
|---|---|---|
| Admin creates a valid employee | employee + user created | `EmployeesApiTests.Create_ValidEmployee_Returns201AndTheNewUserMustChangeTheTemporaryPassword` (the new user signs in with the temporary password and must change it) |
| Admin submits an existing National ID | rejected | `EmployeesApiTests.Create_WithExistingNationalIdInAnyFormat_Returns409OnTheField`; *(Angular)* `EmployeeFormComponent DuplicateNationalId_ShowsTheServerMessageUnderTheField` |
| Employee checks in at 8:00 AM | recorded | `CheckInApiTests.CheckIn_At0800_Returns201Present_ThenAgainReturns409WithTheExactText` |
| Employee checks in again | duplicate message | same test (409 + "You have already checked in today."); *(Angular)* `SecondCheckIn_ShowsTheExactDuplicateMessage` |
| Employee checks in at 9:15 AM | time-window error | `CheckInApiTests.CheckIn_At0915_Returns422WithTheExactText`; *(Angular)* `AfterTheWindow_TheButtonStillCallsTheApiAndShowsTheExactWindowMessage` |
| Employee accesses an admin endpoint | HTTP 403 | `EmployeeAccessTests.EveryEmployeesRoute_AsEmployee_Returns403`, `SessionTests.AdminEndpoint_AsEmployee_Returns403_AndAsAdmin_Returns200` |
| Admin deletes an employee | confirmation required + audited | API: `EmployeesApiTests.Delete_HidesTheEmployeeKeepsAttendanceBlocksLoginAndIsAudited`; UI: *(Angular)* `EmployeeActionsService Delete_Cancelled_SendsNothing`, `Delete_ConfirmationNamesTheEmployeeAndExplainsTheSoftDelete`, `Delete_Confirmed_CallsTheApiAndShowsASuccessToast` |
| Employee uploads an invalid signature | rejected | `SignatureApiTests.Upload_InvalidFile_Returns400`; *(Angular)* `SignatureCaptureComponent WrongTypeOrTooLarge_IsRejectedBeforeUploading` |

### Other notable tests

- **Security:** `LogLeakTests.EmployeeLifecycle_NeverWritesTheRawNationalIdToTheLogs`, `PlatformTests` (security headers,
  generic 500, 429 + `Retry-After`), `SessionTests` (rotation, reuse detection, tampered/expired tokens, password-change
  gate, deactivation within a minute), `LoginTests` (lockout, no account enumeration).
- **Business rules:** late at 08:30:01 (`CheckIn_At083001_IsAcceptedAsLate`), UTC-midnight conversion
  (`BusinessClockTests`), age on birthdays and 29 February (`AgeCalculatorTests`), National ID normalization and masking,
  E.164 phones, temporary-password policy, options validation, startup guards, dashboard numbers on a fixture.
- **Reliability:** `LastAdminConcurrencyTests.TwoAdmins_DeactivatingEachOtherConcurrently_ExactlyOneSucceedsAndOneActiveAdminRemains`
  (the D-28 guard runs inside the transaction behind a roster lock), `TransactionRetryTests` (a one-off transient fault
  forces a real execution-strategy retry; the change is stored exactly once and audited once),
  `GlobalExceptionHandlerTests` (client disconnect → 499, concurrency → 409),
  `CheckInApiTests.CheckIn_AfterDeactivation_Returns401WithTheExactInactiveText`, sorting asserts the actual order for
  every whitelisted key (`EmployeeListTests`).
- **Exports:** `ExportTests` (UTF-8 BOM, Arabic names, formula-injection guard, XLSX formatting),
  `AttendanceAdminApiTests.ExportCsv_HasTheRightFileTypeNameBomAndInjectionGuard`.
- **Architecture:** `LayerDependencyTests` keeps the Clean Architecture dependency rule.
- **Frontend:** auth service (single-flight refresh, never touches Web Storage), interceptors, guards, validators
  (Arabic names, National ID, phone, age 18–100 boundaries), `applyServerErrors`, list table ↔ cards, URL state and
  debounced search, form server errors and concurrency reload, check-in card state mapping and window boundaries,
  verbatim server messages, week navigation, signature client checks and upload, export parameters and file name.
