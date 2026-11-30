using EmployeeManagement.Api.Infrastructure;
using EmployeeManagement.Application;
using EmployeeManagement.Application.Abstractions;
using EmployeeManagement.Infrastructure;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers();
builder.Services.AddHealthChecks();
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<ICurrentUser, CurrentUser>();
builder.Services.AddApplication(builder.Configuration);
builder.Services.AddInfrastructure(builder.Configuration);

var app = builder.Build();

// Migrations (when Database:ApplyMigrationsOnStartup) and the idempotent seeder (when Database:SeedOnStartup).
await app.Services.InitializeDatabaseAsync(app.Lifetime.ApplicationStopping);

app.UseHttpsRedirection();
app.UseAuthorization();

app.MapControllers();

// Liveness only: the process is up and serving requests. Readiness (/health/ready with a database check) comes with P2.
app.MapHealthChecks("/health/live", new HealthCheckOptions { Predicate = _ => false });

await app.RunAsync();

/// <summary>Makes the implicit entry point visible to <c>WebApplicationFactory</c> in the test project.</summary>
public partial class Program;
