using System.Net;
using System.Net.Http.Json;
using EmployeeManagement.Application.Auth;
using EmployeeManagement.Infrastructure.Identity;
using EmployeeManagement.Infrastructure.Persistence;
using EmployeeManagement.Tests.Integration.Fixtures;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace EmployeeManagement.Tests.Integration.Auth;

/// <summary>Refresh rotation and reuse detection, logout, token lifetime, policies and the password-change gate.</summary>
public sealed class SessionTests(SqlServerDatabaseFixture fixture) : DatabaseTestBase(fixture)
{
    [Fact]
    public async Task Refresh_WithValidCookie_RotatesTheCookieAndRevokesTheOldToken()
    {
        using var client = Fixture.Api.CreateApiClient();
        var signedIn = await AuthApi.SignInAsAdminAsync(client);

        using var response = await AuthApi.RefreshAsync(client, signedIn.RefreshCookie);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var rotated = AuthApi.RefreshCookieOf(response);
        rotated.Should().NotBeNullOrEmpty().And.NotBe(signedIn.RefreshCookie);
        (await response.Content.ReadFromJsonAsync<AuthResponse>())!.AccessToken.Should().NotBeNullOrEmpty();

        var old = await FindTokenAsync(signedIn.RefreshCookie);
        old.RevokedReason.Should().Be("rotated");
        old.ReplacedByTokenId.Should().Be((await FindTokenAsync(rotated!)).Id);
    }

    [Fact]
    public async Task Refresh_WithAnAlreadyRotatedToken_RevokesTheWholeFamily()
    {
        using var client = Fixture.Api.CreateApiClient();
        var signedIn = await AuthApi.SignInAsAdminAsync(client);
        using var first = await AuthApi.RefreshAsync(client, signedIn.RefreshCookie);
        var current = AuthApi.RefreshCookieOf(first);

        using var reused = await AuthApi.RefreshAsync(client, signedIn.RefreshCookie);

        reused.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await AuthApi.ProblemAsync(reused)).GetProperty("code").GetString().Should().Be("auth.refresh_invalid");
        AuthApi.RefreshSetCookieHeader(reused).Should().NotBeNull("the cookie is cleared");

        using var legitimate = await AuthApi.RefreshAsync(client, current);
        legitimate.StatusCode.Should().Be(HttpStatusCode.Unauthorized, "reuse revoked every token of the family");
        (await FindTokenAsync(current!)).RevokedReason.Should().Be("reuse_detected");
    }

    [Fact]
    public async Task Refresh_WithoutCookie_Returns401()
    {
        using var client = Fixture.Api.CreateApiClient();

        using var response = await AuthApi.RefreshAsync(client, refreshCookie: null);

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Refresh_AfterSevenDays_IsRejected()
    {
        using var client = Fixture.Api.CreateApiClient();
        var signedIn = await AuthApi.SignInAsAdminAsync(client);
        Fixture.Clock.Advance(TimeSpan.FromDays(7) + TimeSpan.FromMinutes(1));

        using var response = await AuthApi.RefreshAsync(client, signedIn.RefreshCookie);

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Logout_RevokesTheSessionAndClearsTheCookie()
    {
        using var client = Fixture.Api.CreateApiClient();
        var signedIn = await AuthApi.SignInAsAdminAsync(client);

        using var logout = await AuthApi.LogoutAsync(client, signedIn.RefreshCookie);

        logout.StatusCode.Should().Be(HttpStatusCode.NoContent);
        AuthApi.RefreshSetCookieHeader(logout)!.ToLowerInvariant().Should().Contain("expires=").And.Contain("path=/api/auth");
        using var refresh = await AuthApi.RefreshAsync(client, signedIn.RefreshCookie);
        refresh.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Me_WithAccessToken_ReturnsTheCurrentUser()
    {
        using var client = Fixture.Api.CreateApiClient();
        var signedIn = await AuthApi.SignInAsAdminAsync(client);

        using var response = await AuthApi.GetAsync(client, "/api/auth/me", signedIn.AccessToken);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var me = (await response.Content.ReadFromJsonAsync<CurrentUserResponse>())!;
        me.UserId.Should().Be(signedIn.Body.User.UserId);
        me.Email.Should().Be("admin@example.com");
    }

    [Fact]
    public async Task ProtectedEndpoint_WithoutToken_Returns401ProblemDetails()
    {
        using var client = Fixture.Api.CreateApiClient();

        using var response = await AuthApi.GetAsync(client, "/api/test/protected", accessToken: null);

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        response.Headers.WwwAuthenticate.ToString().Should().StartWith("Bearer");
        (await AuthApi.ProblemAsync(response)).GetProperty("code").GetString().Should().Be("auth.unauthenticated");
    }

    [Fact]
    public async Task ProtectedEndpoint_WithTamperedToken_Returns401()
    {
        using var client = Fixture.Api.CreateApiClient();
        var signedIn = await AuthApi.SignInAsAdminAsync(client);
        var tampered = signedIn.AccessToken[..^4] + "AAAA";

        using var response = await AuthApi.GetAsync(client, "/api/test/protected", tampered);

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task AccessToken_After16Minutes_IsRejected()
    {
        using var client = Fixture.Api.CreateApiClient();
        var signedIn = await AuthApi.SignInAsAdminAsync(client);
        Fixture.Clock.Advance(TimeSpan.FromMinutes(16));

        using var response = await AuthApi.GetAsync(client, "/api/test/protected", signedIn.AccessToken);

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task AdminEndpoint_AsEmployee_Returns403_AndAsAdmin_Returns200()
    {
        var account = await AuthApi.CreateEmployeeAccountAsync(Fixture);
        using var client = Fixture.Api.CreateApiClient();
        var employee = await AuthApi.SignInAsync(client, account.UserName, account.Password);
        var admin = await AuthApi.SignInAsAdminAsync(client);

        using var asEmployee = await AuthApi.GetAsync(client, "/api/test/admin", employee.AccessToken);
        using var asAdmin = await AuthApi.GetAsync(client, "/api/test/admin", admin.AccessToken);
        using var selfService = await AuthApi.GetAsync(client, "/api/test/self-service", employee.AccessToken);

        asEmployee.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await AuthApi.ProblemAsync(asEmployee)).GetProperty("code").GetString().Should().Be("auth.forbidden");
        asAdmin.StatusCode.Should().Be(HttpStatusCode.OK);
        selfService.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task TemporaryPassword_BlocksEverythingButAuthUntilChanged()
    {
        var account = await AuthApi.CreateEmployeeAccountAsync(Fixture, mustChangePassword: true);
        using var client = Fixture.Api.CreateApiClient();
        var signedIn = await AuthApi.SignInAsync(client, account.UserName, account.Password);
        signedIn.Body.User.MustChangePassword.Should().BeTrue();

        using var blocked = await AuthApi.GetAsync(client, "/api/test/protected", signedIn.AccessToken);
        blocked.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await AuthApi.ProblemAsync(blocked)).GetProperty("code").GetString().Should().Be("auth.password_change_required");
        using var me = await AuthApi.GetAsync(client, "/api/auth/me", signedIn.AccessToken);
        me.StatusCode.Should().Be(HttpStatusCode.OK);

        using var changed = await AuthApi.PostJsonAsync(
            client,
            "/api/auth/change-password",
            new { currentPassword = account.Password, newPassword = "Brand-New-Pa55!" },
            signedIn.AccessToken);

        changed.StatusCode.Should().Be(HttpStatusCode.OK);
        var session = (await changed.Content.ReadFromJsonAsync<AuthResponse>())!;
        session.User.MustChangePassword.Should().BeFalse();
        using var allowed = await AuthApi.GetAsync(client, "/api/test/protected", session.AccessToken);
        allowed.StatusCode.Should().Be(HttpStatusCode.OK);
        using var oldRefresh = await AuthApi.RefreshAsync(client, signedIn.RefreshCookie);
        oldRefresh.StatusCode.Should().Be(HttpStatusCode.Unauthorized, "changing the password signs out other sessions");
        await AuthApi.SignInAsync(client, account.UserName, "Brand-New-Pa55!");
    }

    [Fact]
    public async Task ChangePassword_WithWrongCurrentPassword_Returns400OnCurrentPassword()
    {
        using var client = Fixture.Api.CreateApiClient();
        var signedIn = await AuthApi.SignInAsAdminAsync(client);

        using var response = await AuthApi.PostJsonAsync(
            client,
            "/api/auth/change-password",
            new { currentPassword = "Not-The-Pa55!", newPassword = "Brand-New-Pa55!" },
            signedIn.AccessToken);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        var errors = (await AuthApi.ProblemAsync(response)).GetProperty("errors");
        errors.GetProperty("currentPassword")[0].GetString().Should().Be("Current password is incorrect.");
    }

    [Fact]
    public async Task ChangePassword_WithWeakNewPassword_Returns400OnNewPassword()
    {
        using var client = Fixture.Api.CreateApiClient();
        var signedIn = await AuthApi.SignInAsAdminAsync(client);

        using var response = await AuthApi.PostJsonAsync(
            client,
            "/api/auth/change-password",
            new { currentPassword = SqlServerDatabaseFixture.AdminPassword, newPassword = "short" },
            signedIn.AccessToken);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await AuthApi.ProblemAsync(response)).GetProperty("errors").TryGetProperty("newPassword", out _).Should().BeTrue();
    }

    [Fact]
    public async Task DeactivatedUser_TokenStopsWorkingWithinAMinute()
    {
        var account = await AuthApi.CreateEmployeeAccountAsync(Fixture);
        using var client = Fixture.Api.CreateApiClient();
        var signedIn = await AuthApi.SignInAsync(client, account.UserName, account.Password);
        using (var before = await AuthApi.GetAsync(client, "/api/test/protected", signedIn.AccessToken))
        {
            before.StatusCode.Should().Be(HttpStatusCode.OK);
        }

        await using (var scope = Fixture.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            await db.Users.Where(u => u.Id == account.UserId).ExecuteUpdateAsync(s => s.SetProperty(u => u.IsActive, false));
        }

        Fixture.Clock.Advance(ActiveUserCache.Lifetime + TimeSpan.FromSeconds(1));

        using var after = await AuthApi.GetAsync(client, "/api/test/protected", signedIn.AccessToken);
        after.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        var problem = await AuthApi.ProblemAsync(after);
        problem.GetProperty("code").GetString().Should().Be("account.inactive");
        problem.GetProperty("detail").GetString().Should().Be("Your account is inactive. Please contact the administrator.");
    }

    private async Task<RefreshToken> FindTokenAsync(string rawToken)
    {
        await using var scope = Fixture.CreateScope();
        var hash = RefreshTokenService.Hash(rawToken);
        return await scope.ServiceProvider.GetRequiredService<AppDbContext>().RefreshTokens.AsNoTracking().SingleAsync(t => t.TokenHash == hash);
    }
}
