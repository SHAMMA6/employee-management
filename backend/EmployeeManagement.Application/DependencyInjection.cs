using EmployeeManagement.Application.Attendance;
using EmployeeManagement.Application.Employees;
using EmployeeManagement.Application.Options;
using EmployeeManagement.Application.Signatures;
using FluentValidation;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace EmployeeManagement.Application;

public static class DependencyInjection
{
    /// <summary>Registers application services and validated options. Invalid configuration fails at startup.</summary>
    public static IServiceCollection AddApplication(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);

        services.AddValidatedOptions<AttendanceOptions, AttendanceOptionsValidator>(configuration, AttendanceOptions.SectionName);
        services.AddValidatedOptions<EmployeeOptions, EmployeeOptionsValidator>(configuration, EmployeeOptions.SectionName);
        services.AddValidatedOptions<SignatureOptions, SignatureOptionsValidator>(configuration, SignatureOptions.SectionName);

        services.AddValidatorsFromAssembly(typeof(DependencyInjection).Assembly);

        services.AddScoped<EmployeeService>();
        services.AddScoped<SignatureService>();
        services.AddScoped<AttendanceService>();
        services.AddScoped<AttendanceExportService>();

        return services;
    }

    private static void AddValidatedOptions<TOptions, TValidator>(
        this IServiceCollection services,
        IConfiguration configuration,
        string sectionName)
        where TOptions : class
        where TValidator : class, IValidateOptions<TOptions>
    {
        services.AddOptions<TOptions>().Bind(configuration.GetSection(sectionName)).ValidateOnStart();
        services.AddSingleton<IValidateOptions<TOptions>, TValidator>();
    }
}
