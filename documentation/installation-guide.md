# Installation, configuration & deployment guide

Three ways to run the system:

| Option | Use it for | Time |
|---|---|---|
| [Docker quick start](#docker-quick-start) | trying the whole system with demo data | ~5 min (first build) |
| [Local development](#local-development) | working on the code (LocalDB + `ng serve`) | ~10 min |
| [IIS deployment](#iis-deployment) | a Windows server without containers | ~30 min |

## Prerequisites

| Tool | Version | Needed for |
|---|---|---|
| Docker Desktop (or Docker Engine + Compose v2) | recent | Docker quick start; ~6 GB free disk for the images |
| .NET SDK | 9.0.3xx (pinned by `backend/global.json`, roll-forward within 9.0) | local development, IIS publish |
| Node.js | 22 LTS (Angular 19 supports 18.19 / 20.11 / 22) | local development |
| SQL Server | LocalDB (`MSSQLLocalDB`, ships with Visual Studio) or any SQL Server 2019+ | local development |
| PowerShell 5.1+ or a POSIX shell | | `scripts/setup` |

Use the **project-local** Angular CLI (`npx ng …` or the npm scripts). A globally installed `ng` of another major
version is not needed and should not be used.

## Docker quick start

```powershell
./scripts/setup.ps1            # Windows  (macOS/Linux: ./scripts/setup.sh)
docker compose up --build
```

Open <http://localhost:8080> and sign in with the logins printed by the setup script (see [Demo accounts](#demo-accounts)).

- `scripts/setup` generates random secrets into a git-ignored `.env` (SQL `sa` password, JWT signing key, admin and
  demo passwords) and stores the same values in .NET user-secrets for local development. Running it again keeps
  existing values; `-Force` / `--force` regenerates them (drop the database afterwards, because the admin password is
  only applied when the account is created). `-DockerOnly` / `--docker-only` skips user-secrets.
- `docker compose` starts three containers: `db` (SQL Server 2022 Developer), `api` (ASP.NET Core 9, environment
  `Demo`) and `web` (nginx with the Angular build). The API migrates and seeds the database on startup; `web` waits until
  the API's `/health/ready` passes.
- Swagger UI: <http://localhost:8080/swagger>. SQL Server is published on `localhost,14333` for SSMS (user `sa`). Both ports are bound to `127.0.0.1`, so the demo stack is not reachable from the network; the demo API also connects as `sa`, which is acceptable for a throwaway local container only (a production database uses a least-privilege login, see the production checklist).
- Missing secrets fail fast: `docker compose` stops with "run scripts/setup.ps1 or scripts/setup.sh first".
- The Docker demo serves plain HTTP on `localhost`. Chrome, Edge and Firefox accept the `Secure` refresh cookie on
  `http://localhost`; Safari does not, so use another browser for the Docker demo.
- Apple-silicon Macs run the SQL Server image under Rosetta emulation (enable it in Docker Desktop).
- Stop with `docker compose down`; add `-v` to delete the database and signature volumes.

## Local development

1. **Secrets and demo logins**

   ```powershell
   ./scripts/setup.ps1
   ```

2. **API** (migrates and seeds LocalDB `EmployeeManagement_Dev` on first start)

   ```powershell
   dotnet dev-certs https --trust          # once per machine
   dotnet run --project backend/EmployeeManagement.Api --launch-profile https
   ```

   The API listens on <https://localhost:7080> (Swagger at `/swagger`). To use another SQL Server, set
   `ConnectionStrings:Default` with `dotnet user-secrets set "ConnectionStrings:Default" "<connection string>" --project backend/EmployeeManagement.Api`.

3. **Angular app**

   ```powershell
   cd frontend/employee-management-ui
   npm ci
   npm start                               # ng serve with proxy.conf.json: /api → https://localhost:7080
   ```

   Open <http://localhost:4200>.

4. **Tests and checks** — see the [testing guide](testing.md).

### Demo accounts

Development and the Docker demo seed demo data (never in Production):

| Account | Sign in with | Password |
|---|---|---|
| Administrator | `admin` or `admin@example.com` | `SEED_ADMIN_PASSWORD` from `.env` (printed by `scripts/setup`) |
| Employees | `EMP-00002` … `EMP-00013`, or their email | `SEED_DEMO_USER_PASSWORD` from `.env` |
| Inactive employee | `EMP-00013` | same as employees; shows "Your account is inactive. Please contact the administrator." |

The administrator is linked to employee profile `EMP-00001`, so it can use "My workspace" and check in too.

### Demo clock

In Development and Demo the admin can simulate the business time (toolbar → user menu → **Demo tools**), for example
08:00 to check in on time or 09:15 to see the window message. The banner at the top shows when the clock is simulated.
The API refuses to start in Production with the demo clock enabled.

## Configuration reference

Settings live in `backend/EmployeeManagement.Api/appsettings.json` (defaults), `appsettings.Development.json`,
`appsettings.Demo.json`, and environment variables / user-secrets / Azure Key Vault for secrets. Environment
variables use `__` for nesting, e.g. `Attendance__TimeZoneId`.

| Section | Key | Default | Notes |
|---|---|---|---|
| `ConnectionStrings` | `Default` | — | required |
| `Attendance` | `TimeZoneId` | `Asia/Dubai` | IANA ID, validated at startup |
| | `CheckInWindowStart` / `CheckInWindowEnd` | `07:30:00` / `09:00:00` | end is inclusive to the second (09:00:00 allowed, 09:00:01 not) |
| | `LateAfter` | `08:30:00` | check-ins after it are `Late` |
| | `WeekStartsOn`, `WorkingDays` | `Monday`, Mon–Fri | weekly summaries; non-working days show as "Day off" |
| | `WeeklyTargetHours` | `40` | progress display only |
| `Employees` | `NationalIdPattern` | `^[A-Z0-9]{5,20}$` | applied after normalization |
| | `DefaultPhoneRegion` | `AE` | for numbers without a country code |
| | `MinimumAge` / `MaximumAge` | `18` / `100` | |
| `Signatures` | `MaxBytes`, `MaxWidth`, `MaxHeight` | 1 MB, 2000, 2000 | |
| | `StoragePath` | `App_Data/signatures` | relative to the content root; keep it outside the web root |
| `Jwt` | `Issuer`, `Audience` | `ems-api`, `ems-web` | |
| | `SigningKey` | — | **secret**, at least 32 bytes |
| | `AccessTokenMinutes` / `RefreshTokenDays` | `15` / `7` | |
| `Security` | `EnforceHttps` | `true` | HTTPS redirection + HSTS; must be true in Production |
| | `AllowedOrigins` | `[]` | CORS allowlist (only needed when the SPA is on another origin) |
| | `KnownProxies` | `[]` | reverse-proxy IPs whose `X-Forwarded-For` is trusted (rate limits per client IP) |
| `RateLimiting` | `LoginPermitsPerMinute` / `AttendancePermitsPerMinute` | `5` / `10` | per IP / per user |
| `DemoClock` | `Enabled` | `false` | Development/Demo only |
| `Database` | `ApplyMigrationsOnStartup` | `false` | `true` in Development and Docker |
| | `SeedOnStartup` | `true` | roles + admin (+ demo data when enabled) |
| `Seed` | `AdminEmail` | `admin@example.com` | |
| | `AdminPassword` | — | **secret**, required on first start |
| | `AdminMustChangePassword` | `true` | `false` only in Development/Demo |
| | `DemoData`, `DemoUserPassword` | `false`, — | Development/Demo only |
| `KeyVault` | `Uri` | empty | when set, secrets are read from Azure Key Vault with `DefaultAzureCredential` |

### Environments

| Environment | Database | Swagger | Demo clock | Demo data | HTTPS |
|---|---|---|---|---|---|
| Development | LocalDB | yes | yes | yes | dev certificate (`https://localhost:7080`) |
| Demo (Docker) | `db` container | yes | yes | yes | HTTP on localhost |
| Production | from configuration / Key Vault | no | refused at startup | refused at startup | enforced + HSTS |

## IIS deployment

1. **Server prerequisites:** IIS with the *ASP.NET Core 9.0 Hosting Bundle*, the *URL Rewrite* module, and
   *Application Request Routing* (only if the SPA and API are separate sites). A SQL Server database and an HTTPS
   certificate.
2. **Database:** create an empty database and run [`database/migrations/ems-schema.sql`](../database/migrations/ems-schema.sql)
   (idempotent), or set `Database:ApplyMigrationsOnStartup=true` for the first start.
3. **Publish the API**

   ```powershell
   dotnet publish backend/EmployeeManagement.Api -c Release -o C:\inetpub\ems\api
   ```

   Create an application pool (*No Managed Code*, identity with read access to the folder and **write access to the
   signature folder only**). Create a site or application for `C:\inetpub\ems\api` (e.g. `https://ems.example.com/api` as an
   application, or a separate host name).
4. **Configure secrets** as application-pool environment variables (or Key Vault): `ConnectionStrings__Default`,
   `Jwt__SigningKey`, `Seed__AdminPassword`, `ASPNETCORE_ENVIRONMENT=Production`. Set `Signatures__StoragePath` to a
   folder outside `wwwroot`, e.g. `D:\ems-data\signatures`. Startup fails with a clear message when a required secret is
   missing or weak.
5. **Build and deploy the SPA**

   ```powershell
   cd frontend/employee-management-ui; npm ci; npm run build
   # copy dist/employee-management-ui/browser/* to C:\inetpub\ems\web
   ```

   Add a `web.config` with a URL Rewrite rule that serves `index.html` for unknown paths (SPA fallback) and does not
   rewrite `/api`, `/health` or files that exist. Serve the API under the same host name (`/api` application or an ARR
   reverse-proxy rule), so the browser stays on one origin; otherwise list the SPA origin in `Security:AllowedOrigins`.
6. **HTTPS:** bind the certificate to the site and keep `Security:EnforceHttps=true` (HTTPS redirection + HSTS).
   Add the same security headers and CSP as [`nginx/security-headers.conf`](../frontend/employee-management-ui/nginx/security-headers.conf)
   to the SPA site (`<httpProtocol><customHeaders>` in `web.config`).
7. **First sign-in:** sign in as `admin` with `Seed:AdminPassword`; you are asked to change it immediately.

## Production checklist

- [ ] `ASPNETCORE_ENVIRONMENT=Production` (Swagger UI, demo clock and demo data are off; the guards refuse them).
- [ ] Secrets from environment variables or Key Vault only; nothing in `appsettings*.json`.
- [ ] `Jwt:SigningKey` is random and at least 32 bytes; rotate it to sign everyone out.
- [ ] HTTPS enforced (`Security:EnforceHttps=true`), valid certificate, HSTS.
- [ ] `Security:KnownProxies` lists the reverse proxy, so rate limits see real client IPs.
- [ ] The signature folder is outside the web root, backed up, and writable only by the app identity.
- [ ] Database backups scheduled; the app login has only the rights it needs (no `sa`).
- [ ] Admin password changed at first sign-in; at least two active administrators.
- [ ] Logs shipped somewhere durable (Serilog console output to the host's log collector).
