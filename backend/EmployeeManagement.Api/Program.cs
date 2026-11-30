using Microsoft.AspNetCore.Diagnostics.HealthChecks;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers();
builder.Services.AddHealthChecks();

var app = builder.Build();

app.UseHttpsRedirection();
app.UseAuthorization();

app.MapControllers();

// Liveness only: the process is up and serving requests. Readiness (/health/ready with a database check) comes with P2.
app.MapHealthChecks("/health/live", new HealthCheckOptions { Predicate = _ => false });

app.Run();

/// <summary>Makes the implicit entry point visible to <c>WebApplicationFactory</c> in the test project.</summary>
public partial class Program;
