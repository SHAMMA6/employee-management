using System.Text.Json.Serialization;
using Azure.Identity;
using EmployeeManagement.Api.Infrastructure;
using EmployeeManagement.Application;
using EmployeeManagement.Application.Abstractions;
using EmployeeManagement.Infrastructure;
using EmployeeManagement.Infrastructure.Identity;
using EmployeeManagement.Infrastructure.Persistence;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.Extensions.Options;
using Serilog;

var builder = WebApplication.CreateBuilder(args);

// Secrets from Azure Key Vault when configured (PLAN §8 S13); otherwise user-secrets, .env or environment variables.
if (builder.Configuration["KeyVault:Uri"] is { Length: > 0 } keyVaultUri)
{
    builder.Configuration.AddAzureKeyVault(new Uri(keyVaultUri), new DefaultAzureCredential());
}

// Serilog: console sink, request logging and enrichers. Request and response bodies are never logged.
builder.Services.AddSerilog((services, logger) => logger
    .ReadFrom.Configuration(builder.Configuration)
    .ReadFrom.Services(services)
    .Enrich.FromLogContext());

builder.Services
    .AddControllers(options =>
    {
        options.Filters.Add<FluentValidationFilter>();
        // FluentValidation owns validation messages; skip MVC's implicit [Required] on non-nullable properties.
        options.SuppressImplicitRequiredAttributeForNonNullableReferenceTypes = true;
    })
    .AddJsonOptions(options => options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()))
    .ConfigureApiBehaviorOptions(options =>
        options.InvalidModelStateResponseFactory = context => FluentValidationFilter.ValidationProblem(context.HttpContext, context.ModelState))
    .ConfigureApplicationPartManager(manager =>
        manager.FeatureProviders.Add(new DemoClockFeatureProvider(builder.Configuration.GetValue<bool>("DemoClock:Enabled"))));

builder.Services.AddProblemDetails(options =>
    options.CustomizeProblemDetails = context => ApiProblems.Enrich(context.ProblemDetails, context.HttpContext));
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();

builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<ICurrentUser, CurrentUser>();
builder.Services.AddApplication(builder.Configuration);
builder.Services.AddInfrastructure(builder.Configuration);

builder.Services.AddApiAuthentication();
builder.Services.AddApiRateLimiting(builder.Configuration);
builder.Services.AddApiSecurity(builder.Configuration);
builder.Services.AddHealthChecks().AddDbContextCheck<AppDbContext>("database", tags: ["ready"]);

if (SwaggerSetup.IsEnabled(builder.Environment))
{
    builder.Services.AddApiSwagger();
}

var app = builder.Build();

StartupGuards.EnsureSafe(app.Configuration, app.Environment);

// Migrations (when Database:ApplyMigrationsOnStartup) and the idempotent seeder (when Database:SeedOnStartup).
await app.Services.InitializeDatabaseAsync(app.Lifetime.ApplicationStopping);

var security = app.Services.GetRequiredService<IOptions<SecurityOptions>>().Value;

app.UseMiddleware<SecurityHeadersMiddleware>();
app.UseForwardedHeaders();
app.UseExceptionHandler();

if (security.EnforceHttps)
{
    if (!app.Environment.IsDevelopment())
    {
        app.UseHsts();
    }

    app.UseHttpsRedirection();
}

app.UseStatusCodePages();
app.UseSerilogRequestLogging(options =>
    options.EnrichDiagnosticContext = (diagnostics, httpContext) =>
    {
        diagnostics.Set("ClientIp", httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown");
        if (httpContext.User.FindFirst(AuthClaims.Subject)?.Value is { } userId)
        {
            diagnostics.Set("UserId", userId);
        }
    });

if (SwaggerSetup.IsEnabled(app.Environment))
{
    app.UseSwagger();
    app.UseSwaggerUI(options =>
    {
        options.SwaggerEndpoint("/swagger/v1/swagger.json", "EMS API v1");
        options.DocumentTitle = "EMS API";
    });
}

// Order per PLAN §8 S5: Routing → CORS → Authentication → RateLimiter → Authorization.
app.UseRouting();
app.UseCors();
app.UseAuthentication();
app.UseRateLimiter();
app.UseAuthorization();

app.MapControllers();
app.MapHealthChecks("/health/live", new HealthCheckOptions { Predicate = _ => false }).AllowAnonymous();
app.MapHealthChecks("/health/ready", new HealthCheckOptions { Predicate = check => check.Tags.Contains("ready") }).AllowAnonymous();

await app.RunAsync();

/// <summary>Makes the implicit entry point visible to <c>WebApplicationFactory</c> in the test project.</summary>
public partial class Program;
