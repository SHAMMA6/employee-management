using EmployeeManagement.Application.Abstractions;
using EmployeeManagement.Application.Options;
using EmployeeManagement.Infrastructure.Export;
using EmployeeManagement.Infrastructure.Files;
using EmployeeManagement.Infrastructure.Identity;
using EmployeeManagement.Infrastructure.Persistence;
using EmployeeManagement.Infrastructure.Persistence.Interceptors;
using EmployeeManagement.Infrastructure.Persistence.Queries;
using EmployeeManagement.Infrastructure.Persistence.Repositories;
using EmployeeManagement.Infrastructure.Persistence.Seeding;
using EmployeeManagement.Infrastructure.Time;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace EmployeeManagement.Infrastructure;

public static class DependencyInjection
{
    public const string ConnectionStringName = "Default";

    /// <summary>Registers persistence, Identity stores, time and seeding. The API registers <see cref="ICurrentUser"/>.</summary>
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);

        services.AddOptions<DatabaseOptions>().Bind(configuration.GetSection(DatabaseOptions.SectionName));
        services.AddOptions<SeedOptions>().Bind(configuration.GetSection(SeedOptions.SectionName));

        AddTime(services, configuration);
        AddPersistence(services, configuration);
        AddIdentity(services, configuration);

        services.AddScoped<DbInitializer>();
        return services;
    }

    private static void AddIdentity(IServiceCollection services, IConfiguration configuration)
    {
        services.AddIdentityCore<ApplicationUser>(options =>
            {
                // PLAN §8 S1 and S6.
                options.Password.RequiredLength = 8;
                options.Password.RequireDigit = true;
                options.Password.RequireLowercase = true;
                options.Password.RequireUppercase = true;
                options.Password.RequireNonAlphanumeric = true;
                options.Lockout.MaxFailedAccessAttempts = 5;
                options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
                options.Lockout.AllowedForNewUsers = true;
                options.User.RequireUniqueEmail = true;
            })
            .AddRoles<ApplicationRole>()
            .AddEntityFrameworkStores<AppDbContext>();

        services.AddOptions<JwtOptions>().Bind(configuration.GetSection(JwtOptions.SectionName)).ValidateOnStart();
        services.AddSingleton<IValidateOptions<JwtOptions>, JwtOptionsValidator>();

        services.AddSingleton<JwtTokenService>();
        services.AddSingleton<ActiveUserCache>();
        services.AddScoped<UserStatusService>();
        services.AddScoped<RefreshTokenService>();
        services.AddScoped<IAuthService, AuthService>();
        services.AddScoped<IIdentityService, IdentityService>();
    }

    /// <summary>Runs <see cref="DbInitializer"/> in its own scope: migrations (when configured) and seeding.</summary>
    public static async Task InitializeDatabaseAsync(this IServiceProvider services, CancellationToken cancellationToken)
    {
        await using var scope = services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<DbInitializer>().InitializeAsync(cancellationToken);
    }

    private static void AddTime(IServiceCollection services, IConfiguration configuration)
    {
        if (configuration.GetValue<bool>("DemoClock:Enabled"))
        {
            services.TryAddSingleton(_ => new AdjustableTimeProvider(TimeProvider.System));
            services.TryAddSingleton<TimeProvider>(sp => sp.GetRequiredService<AdjustableTimeProvider>());
        }
        else
        {
            services.TryAddSingleton(TimeProvider.System);
        }

        services.AddSingleton<IBusinessClock, BusinessClock>();
    }

    private static void AddPersistence(IServiceCollection services, IConfiguration configuration)
    {
        services.AddScoped<AuditScope>();
        services.AddScoped<IAuditScope>(sp => sp.GetRequiredService<AuditScope>());
        services.AddScoped<AuditableEntityInterceptor>();
        services.AddScoped<AuditTrailInterceptor>();
        services.AddSingleton<DbExceptionTranslationInterceptor>();

        services.AddDbContext<AppDbContext>((sp, options) =>
        {
            options.UseSqlServer(
                configuration.GetConnectionString(ConnectionStringName),
                sql => sql.EnableRetryOnFailure(maxRetryCount: 5, maxRetryDelay: TimeSpan.FromSeconds(10), errorNumbersToAdd: null));

            // Order matters: stamps first, then the audit trail reads the final values.
            options.AddInterceptors(
                sp.GetRequiredService<AuditableEntityInterceptor>(),
                sp.GetRequiredService<AuditTrailInterceptor>(),
                sp.GetRequiredService<DbExceptionTranslationInterceptor>());

            options.ConfigureWarnings(warnings => warnings
                // Unique-violation messages contain the duplicate value (e.g. a National ID). Failed saves are re-thrown and
                // handled upstream, so EF's own error logs are lowered to Debug to keep raw values out of the logs.
                .Log((CoreEventId.SaveChangesFailed, LogLevel.Debug), (RelationalEventId.CommandError, LogLevel.Debug))
                // Attendance rows intentionally outlive (soft-deleted) employees hidden by the Employee query filter.
                .Ignore(CoreEventId.PossibleIncorrectRequiredNavigationWithQueryFilterInteractionWarning));
        });

        services.AddScoped<IUnitOfWork, UnitOfWork>();
        services.AddScoped<IEmployeeRepository, EmployeeRepository>();
        services.AddScoped<IAttendanceRepository, AttendanceRepository>();
        services.AddScoped<IEmployeeQueries, EmployeeQueries>();
        services.AddScoped<IAttendanceQueries, AttendanceQueries>();
        services.AddScoped<IDashboardQueries, DashboardQueries>();
        services.AddScoped<IAuditLogQueries, AuditLogQueries>();
        services.AddSingleton<IAttendanceExporter, CsvAttendanceExporter>();
        services.AddSingleton<IAttendanceExporter, XlsxAttendanceExporter>();

        // Relative storage paths resolve against the content root when hosted, else the application directory.
        services.AddSingleton<IFileStorage>(sp => new LocalFileStorage(
            sp.GetRequiredService<IOptions<SignatureOptions>>(),
            sp.GetService<IHostEnvironment>()?.ContentRootPath ?? AppContext.BaseDirectory));
        services.AddSingleton<IImageProcessor, SkiaImageProcessor>();
    }
}
