using EmployeeManagement.Application.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.OpenApi.Models;
using Swashbuckle.AspNetCore.SwaggerGen;

namespace EmployeeManagement.Api.Infrastructure;

/// <summary>Swagger/OpenAPI with the JWT "Authorize" button and XML comments. Development and Demo only (PLAN D-26).</summary>
public static class SwaggerSetup
{
    public const string SchemeName = "Bearer";

    public static bool IsEnabled(IHostEnvironment environment) =>
        environment.IsDevelopment() || environment.IsEnvironment("Demo");

    public static IServiceCollection AddApiSwagger(this IServiceCollection services)
    {
        services.AddEndpointsApiExplorer();
        services.AddSwaggerGen(options =>
        {
            options.SwaggerDoc("v1", new OpenApiInfo
            {
                Title = "Employee Management & Attendance API",
                Version = "v1",
                Description = "Sign in with POST /api/auth/login, then click Authorize and paste the accessToken. "
                    + "Errors are RFC 9457 ProblemDetails with a stable `code`.",
            });

            options.AddSecurityDefinition(SchemeName, new OpenApiSecurityScheme
            {
                Type = SecuritySchemeType.Http,
                Scheme = "bearer",
                BearerFormat = "JWT",
                Description = "The accessToken from POST /api/auth/login (without the 'Bearer ' prefix).",
            });
            options.OperationFilter<AuthorizeOperationFilter>();

            foreach (var assembly in new[] { typeof(Program).Assembly, typeof(LoginRequest).Assembly })
            {
                var xmlPath = Path.Combine(AppContext.BaseDirectory, $"{assembly.GetName().Name}.xml");
                if (File.Exists(xmlPath))
                {
                    options.IncludeXmlComments(xmlPath, includeControllerXmlComments: true);
                }
            }

            options.SupportNonNullableReferenceTypes();
        });

        return services;
    }
}

/// <summary>Marks every non-anonymous operation as requiring the bearer token and documents 401/403.</summary>
internal sealed class AuthorizeOperationFilter : IOperationFilter
{
    public void Apply(OpenApiOperation operation, OperationFilterContext context)
    {
        if (context.ApiDescription.ActionDescriptor.EndpointMetadata.OfType<IAllowAnonymous>().Any())
        {
            return;
        }

        operation.Security ??= [];
        operation.Security.Add(new OpenApiSecurityRequirement
        {
            [new OpenApiSecurityScheme
            {
                Reference = new OpenApiReference { Type = ReferenceType.SecurityScheme, Id = SwaggerSetup.SchemeName },
            }] = [],
        });
        operation.Responses.TryAdd("401", new OpenApiResponse { Description = "Not signed in, or the token is invalid or expired." });
        operation.Responses.TryAdd("403", new OpenApiResponse { Description = "Signed in but not allowed (role, or a pending password change)." });
    }
}
