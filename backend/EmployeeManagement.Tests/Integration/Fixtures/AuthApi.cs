using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using EmployeeManagement.Application.Auth;
using EmployeeManagement.Domain.Employees;
using EmployeeManagement.Infrastructure.Identity;
using EmployeeManagement.Infrastructure.Persistence;
using EmployeeManagement.Infrastructure.Persistence.Seeding;
using FluentAssertions;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;

namespace EmployeeManagement.Tests.Integration.Fixtures;

/// <summary>A user created for a test, with its plain password.</summary>
public sealed record TestAccount(Guid UserId, Guid EmployeeId, string UserName, string Email, string Password);

/// <summary>A signed-in session as the browser would hold it.</summary>
public sealed record SignedIn(AuthResponse Body, string RefreshCookie)
{
    public string AccessToken => Body.AccessToken;
}

/// <summary>HTTP helpers for the auth endpoints and test accounts.</summary>
public static class AuthApi
{
    public const string EmployeePassword = "Employee-Pa55!";

    public static Task<HttpResponseMessage> LoginAsync(HttpClient client, string userNameOrEmail, string password) =>
        client.PostAsJsonAsync("/api/auth/login", new { userNameOrEmail, password });

    public static async Task<SignedIn> SignInAsync(HttpClient client, string userNameOrEmail, string password)
    {
        using var response = await LoginAsync(client, userNameOrEmail, password);
        response.StatusCode.Should().Be(System.Net.HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        return new SignedIn((await response.Content.ReadFromJsonAsync<AuthResponse>())!, RefreshCookieOf(response)!);
    }

    public static Task<SignedIn> SignInAsAdminAsync(HttpClient client) =>
        SignInAsync(client, DbInitializer.AdminUserName, SqlServerDatabaseFixture.AdminPassword);

    public static Task<HttpResponseMessage> RefreshAsync(HttpClient client, string? refreshCookie) =>
        client.SendAsync(WithCookie(new HttpRequestMessage(HttpMethod.Post, "/api/auth/refresh-token"), refreshCookie));

    public static Task<HttpResponseMessage> LogoutAsync(HttpClient client, string? refreshCookie) =>
        client.SendAsync(WithCookie(new HttpRequestMessage(HttpMethod.Post, "/api/auth/logout"), refreshCookie));

    public static Task<HttpResponseMessage> GetAsync(HttpClient client, string path, string? accessToken)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, path);
        if (accessToken is not null)
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        }

        return client.SendAsync(request);
    }

    public static Task<HttpResponseMessage> PostJsonAsync(HttpClient client, string path, object body, string? accessToken)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, path) { Content = JsonContent.Create(body) };
        if (accessToken is not null)
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        }

        return client.SendAsync(request);
    }

    /// <summary>The raw Set-Cookie header for the refresh cookie, if the response set one.</summary>
    public static string? RefreshSetCookieHeader(HttpResponseMessage response) =>
        response.Headers.TryGetValues("Set-Cookie", out var values)
            ? values.FirstOrDefault(v => v.StartsWith("ems_refresh=", StringComparison.Ordinal))
            : null;

    public static string? RefreshCookieOf(HttpResponseMessage response)
    {
        var header = RefreshSetCookieHeader(response);
        if (header is null)
        {
            return null;
        }

        var value = header["ems_refresh=".Length..].Split(';')[0];
        return value.Length == 0 ? null : value;
    }

    public static async Task<JsonElement> ProblemAsync(HttpResponseMessage response)
    {
        response.Content.Headers.ContentType?.MediaType.Should().Be("application/problem+json");
        return (await response.Content.ReadFromJsonAsync<JsonElement>())!;
    }

    public static async Task<TestAccount> CreateEmployeeAccountAsync(
        SqlServerDatabaseFixture fixture,
        bool isActive = true,
        bool mustChangePassword = false)
    {
        await using var scope = fixture.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();

        var employee = TestData.NewEmployee(TestData.UniqueNationalId(), "Layla", "Nasser");
        if (!isActive)
        {
            employee.Deactivate();
        }

        db.Employees.Add(employee);
        await db.SaveChangesAsync();

        var user = new ApplicationUser
        {
            UserName = employee.EmployeeNumber,
            Email = $"{employee.EmployeeNumber.ToLowerInvariant()}@example.com",
            EmailConfirmed = true,
            EmployeeId = employee.Id,
            IsActive = isActive,
            MustChangePassword = mustChangePassword,
            CreatedAtUtc = fixture.Clock.GetUtcNow().UtcDateTime,
            LockoutEnabled = true,
        };
        (await users.CreateAsync(user, EmployeePassword)).Succeeded.Should().BeTrue();
        (await users.AddToRoleAsync(user, nameof(EmployeeRole.Employee))).Succeeded.Should().BeTrue();

        return new TestAccount(user.Id, employee.Id, user.UserName, user.Email, EmployeePassword);
    }

    private static HttpRequestMessage WithCookie(HttpRequestMessage request, string? refreshCookie)
    {
        if (refreshCookie is not null)
        {
            request.Headers.Add("Cookie", $"ems_refresh={refreshCookie}");
        }

        return request;
    }
}
