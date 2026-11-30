using System.Text.Json;
using EmployeeManagement.Application.Abstractions;
using EmployeeManagement.Application.Options;
using EmployeeManagement.Domain.Attendance;
using EmployeeManagement.Domain.Employees;
using EmployeeManagement.Domain.Shared;
using EmployeeManagement.Infrastructure.Files;
using EmployeeManagement.Infrastructure.Identity;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace EmployeeManagement.Infrastructure.Persistence.Seeding;

/// <summary>
/// Applies migrations (when configured) and seeds roles, the admin account (linked to profile EMP-00001 on a fresh database)
/// and optional demo data (PLAN §11.3). Every step checks before it writes, so running it again changes nothing.
/// </summary>
public sealed partial class DbInitializer(
    AppDbContext dbContext,
    UserManager<ApplicationUser> userManager,
    RoleManager<ApplicationRole> roleManager,
    IUnitOfWork unitOfWork,
    IAuditScope auditScope,
    IFileStorage fileStorage,
    IBusinessClock clock,
    TimeProvider timeProvider,
    IOptions<DatabaseOptions> databaseOptions,
    IOptions<SeedOptions> seedOptions,
    IOptions<AttendanceOptions> attendanceOptions,
    ILogger<DbInitializer> logger)
{
    public const string AdminUserName = "admin";
    internal const string AdminNationalId = "ADMIN00001";

    private readonly SeedOptions _seed = seedOptions.Value;

    public async Task InitializeAsync(CancellationToken cancellationToken)
    {
        if (databaseOptions.Value.ApplyMigrationsOnStartup)
        {
            LogApplyingMigrations(logger);
            await dbContext.Database.MigrateAsync(cancellationToken);
        }

        if (databaseOptions.Value.SeedOnStartup)
        {
            await SeedAsync(cancellationToken);
        }
    }

    public async Task SeedAsync(CancellationToken cancellationToken)
    {
        // Seed rows are setup, not user actions: keep them out of the audit trail.
        using var suppressAudit = auditScope.Suppress();

        await EnsureRolesAsync();
        await EnsureAdminAsync(cancellationToken);

        if (_seed.DemoData)
        {
            await EnsureDemoDataAsync(cancellationToken);
        }
    }

    private async Task EnsureRolesAsync()
    {
        foreach (var role in Enum.GetNames<EmployeeRole>())
        {
            if (!await roleManager.RoleExistsAsync(role))
            {
                EnsureSucceeded(await roleManager.CreateAsync(new ApplicationRole(role)), $"create role {role}");
            }
        }
    }

    private async Task EnsureAdminAsync(CancellationToken cancellationToken)
    {
        if (await userManager.FindByNameAsync(AdminUserName) is not null)
        {
            return;
        }

        var password = Required(_seed.AdminPassword, "Seed:AdminPassword");
        await unitOfWork.ExecuteInTransactionAsync(
            async token =>
            {
                var profile = Employee.Create("System", "Administrator", "+971500000001", AdminNationalId, new DateOnly(1985, 1, 1));
                dbContext.Employees.Add(profile);
                await dbContext.SaveChangesAsync(token);

                await CreateUserAsync(AdminUserName, _seed.AdminEmail, password, profile.Id, EmployeeRole.Admin, _seed.AdminMustChangePassword, isActive: true);
            },
            cancellationToken);

        LogAdminCreated(logger, AdminUserName);
    }

    private async Task EnsureDemoDataAsync(CancellationToken cancellationToken)
    {
        var password = Required(_seed.DemoUserPassword, "Seed:DemoUserPassword");
        var demoData = await LoadDemoDataAsync(cancellationToken);
        var options = attendanceOptions.Value;
        var window = options.ToCheckInWindow();
        var today = clock.Now().Date;
        var created = 0;

        for (var index = 0; index < demoData.Employees.Count; index++)
        {
            var demo = demoData.Employees[index];
            var nationalId = NationalIdMasker.Normalize(demo.NationalId);
            if (await dbContext.Employees.IgnoreQueryFilters().AnyAsync(e => e.NationalId == nationalId, cancellationToken))
            {
                continue;
            }

            // One deterministic sequence per employee, so a partial earlier run does not change the others.
            var random = new Random(demoData.Attendance.RandomSeed + index);

            await unitOfWork.ExecuteInTransactionAsync(
                async token =>
                {
                    var employee = Employee.Create(demo.FirstName, demo.LastName, demo.PhoneNumber, demo.NationalId, demo.DateOfBirth, demo.IsActive);
                    if (demo.HasSignature)
                    {
                        employee.SetSignature(await fileStorage.SavePngAsync(DemoSignatureRenderer.Render(random), token));
                    }

                    dbContext.Employees.Add(employee);
                    await dbContext.SaveChangesAsync(token);

                    await CreateUserAsync(employee.EmployeeNumber, demo.Email, password, employee.Id, EmployeeRole.Employee, mustChangePassword: false, demo.IsActive);

                    dbContext.AttendanceRecords.AddRange(GenerateAttendance(employee.Id, today, options, window, demoData.Attendance, random));
                    await dbContext.SaveChangesAsync(token);
                },
                cancellationToken);
            created++;
        }

        LogDemoDataSeeded(logger, created);
    }

    /// <summary>
    /// Past working days only (never today, so the demo can check in): mostly on time, some late, some absent and a few
    /// missing check-outs.
    /// </summary>
    private IEnumerable<AttendanceRecord> GenerateAttendance(
        Guid employeeId,
        DateOnly today,
        AttendanceOptions options,
        CheckInWindow window,
        DemoAttendanceSettings settings,
        Random random)
    {
        var firstDay = WeekCalculator.StartOfWeek(today, options.WeekStartsOn).AddDays(-7 * settings.Weeks);

        for (var date = firstDay; date < today; date = date.AddDays(1))
        {
            if (!options.WorkingDays.Contains(date.DayOfWeek) || random.NextDouble() < settings.AbsentRate)
            {
                continue;
            }

            var isLate = random.NextDouble() < settings.LateRate;
            var checkIn = isLate
                ? RandomTime(random, window.LateAfter.Add(TimeSpan.FromSeconds(1)), window.End)
                : RandomTime(random, window.Start, window.LateAfter);

            var record = AttendanceRecord.CheckIn(employeeId, date, clock.ToUtc(date, checkIn), window.StatusFor(checkIn));
            if (random.NextDouble() >= settings.MissingCheckOutRate)
            {
                record.CheckOut(clock.ToUtc(date, RandomTime(random, new TimeOnly(16, 0), new TimeOnly(18, 0))));
            }

            yield return record;
        }
    }

    private async Task CreateUserAsync(
        string userName,
        string email,
        string password,
        Guid employeeId,
        EmployeeRole role,
        bool mustChangePassword,
        bool isActive)
    {
        var user = new ApplicationUser
        {
            UserName = userName,
            Email = email,
            EmailConfirmed = true,
            EmployeeId = employeeId,
            IsActive = isActive,
            MustChangePassword = mustChangePassword,
            CreatedAtUtc = timeProvider.GetUtcNow().UtcDateTime,
            LockoutEnabled = true,
        };

        EnsureSucceeded(await userManager.CreateAsync(user, password), $"create user {userName}");
        EnsureSucceeded(await userManager.AddToRoleAsync(user, role.ToString()), $"add user {userName} to role {role}");
    }

    private async Task<DemoDataFile> LoadDemoDataAsync(CancellationToken cancellationToken)
    {
        var path = Path.IsPathRooted(_seed.DemoDataPath)
            ? _seed.DemoDataPath
            : Path.Combine(AppContext.BaseDirectory, _seed.DemoDataPath);

        await using var stream = File.OpenRead(path);
        return await JsonSerializer.DeserializeAsync<DemoDataFile>(stream, JsonSerializerOptions.Web, cancellationToken)
            ?? throw new InvalidOperationException($"Demo data file '{path}' is empty.");
    }

    private static TimeOnly RandomTime(Random random, TimeOnly from, TimeOnly to) =>
        from.Add(TimeSpan.FromSeconds(random.Next(0, (int)(to - from).TotalSeconds + 1)));

    private static string Required(string value, string settingName) =>
        string.IsNullOrWhiteSpace(value)
            ? throw new InvalidOperationException(
                $"{settingName} is not configured. Run scripts/setup or set it with 'dotnet user-secrets' / an environment variable.")
            : value;

    private static void EnsureSucceeded(IdentityResult result, string operation)
    {
        if (!result.Succeeded)
        {
            var errors = string.Join("; ", result.Errors.Select(e => $"{e.Code}: {e.Description}"));
            throw new InvalidOperationException($"Seeding failed to {operation}: {errors}");
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Applying database migrations")]
    private static partial void LogApplyingMigrations(ILogger logger);

    [LoggerMessage(Level = LogLevel.Information, Message = "Seeded the administrator account '{UserName}'")]
    private static partial void LogAdminCreated(ILogger logger, string userName);

    [LoggerMessage(Level = LogLevel.Information, Message = "Seeded {Count} demo employees")]
    private static partial void LogDemoDataSeeded(ILogger logger, int count);
}
