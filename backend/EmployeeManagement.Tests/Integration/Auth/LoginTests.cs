using System.Net;
using System.Net.Http.Json;
using EmployeeManagement.Application.Auth;
using EmployeeManagement.Infrastructure.Identity;
using EmployeeManagement.Tests.Integration.Fixtures;
using FluentAssertions;
using Microsoft.IdentityModel.JsonWebTokens;

namespace EmployeeManagement.Tests.Integration.Auth;

/// <summary>Spec §12 "Login returns a valid token or secure cookie" plus lockout and inactive accounts (PLAN §10.2).</summary>
public sealed class LoginTests(SqlServerDatabaseFixture fixture) : DatabaseTestBase(fixture)
{
    [Fact]
    public async Task Login_AsSeededAdmin_ReturnsValidTokenAndSecureHttpOnlyRefreshCookie()
    {
        using var client = Fixture.Api.CreateApiClient();

        using var response = await AuthApi.LoginAsync(client, "admin", SqlServerDatabaseFixture.AdminPassword);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var signedIn = new SignedIn((await response.Content.ReadFromJsonAsync<AuthResponse>())!, AuthApi.RefreshCookieOf(response)!);
        var now = Fixture.Clock.GetUtcNow().UtcDateTime;
        signedIn.Body.AccessTokenExpiresAtUtc.Should().Be(now.AddMinutes(15));
        signedIn.Body.User.UserName.Should().Be("admin");
        signedIn.Body.User.Roles.Should().Equal("Admin");
        signedIn.Body.User.DisplayName.Should().Be("System Administrator");
        signedIn.Body.User.EmployeeId.Should().NotBeNull();

        var token = new JsonWebTokenHandler().ReadJsonWebToken(signedIn.AccessToken);
        token.Alg.Should().Be("HS256");
        token.Issuer.Should().Be("ems-api");
        token.Audiences.Should().Equal("ems-web");
        token.Subject.Should().Be(signedIn.Body.User.UserId.ToString());
        token.GetClaim(AuthClaims.Name).Value.Should().Be("admin");
        token.GetClaim(AuthClaims.Role).Value.Should().Be("Admin");
        token.GetClaim(AuthClaims.EmployeeId).Value.Should().Be(signedIn.Body.User.EmployeeId.ToString());
        token.Id.Should().NotBeNullOrEmpty();
        (token.ValidTo - token.IssuedAt).Should().Be(TimeSpan.FromMinutes(15));
        token.TryGetClaim(AuthClaims.MustChangePassword, out _).Should().BeFalse();

        var cookie = AuthApi.RefreshSetCookieHeader(response)!.ToLowerInvariant();
        cookie.Should().Contain("httponly").And.Contain("secure").And.Contain("samesite=strict").And.Contain("path=/api/auth");
        (await response.Content.ReadAsStringAsync()).Should().NotContain(signedIn.RefreshCookie, "the refresh token is only ever sent as a cookie");
        response.Headers.CacheControl!.NoStore.Should().BeTrue();
    }

    [Fact]
    public async Task Login_WithEmailInsteadOfUserName_Succeeds()
    {
        using var client = Fixture.Api.CreateApiClient();

        var signedIn = await AuthApi.SignInAsync(client, "admin@example.com", SqlServerDatabaseFixture.AdminPassword);

        signedIn.Body.User.UserName.Should().Be("admin");
    }

    [Fact]
    public async Task Login_WithWrongPassword_Returns401WithGenericMessage()
    {
        using var client = Fixture.Api.CreateApiClient();

        using var response = await AuthApi.LoginAsync(client, "admin", "Wrong-Pa55!");

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        var problem = await AuthApi.ProblemAsync(response);
        problem.GetProperty("code").GetString().Should().Be("auth.invalid_credentials");
        problem.GetProperty("detail").GetString().Should().Be("Invalid username or password.");
        problem.GetProperty("traceId").GetString().Should().NotBeNullOrEmpty();
        AuthApi.RefreshCookieOf(response).Should().BeNull();
    }

    [Fact]
    public async Task Login_WithUnknownUser_ReturnsTheSameGenericError()
    {
        using var client = Fixture.Api.CreateApiClient();

        using var response = await AuthApi.LoginAsync(client, "EMP-99999", "Whatever-Pa55!");

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await AuthApi.ProblemAsync(response)).GetProperty("code").GetString().Should().Be("auth.invalid_credentials");
    }

    [Fact]
    public async Task Login_AfterFiveWrongPasswords_LocksTheAccountEvenForTheRightPassword()
    {
        var account = await AuthApi.CreateEmployeeAccountAsync(Fixture);
        using var client = Fixture.Api.CreateApiClient();

        for (var attempt = 1; attempt <= 4; attempt++)
        {
            using var wrong = await AuthApi.LoginAsync(client, account.UserName, "Wrong-Pa55!");
            (await AuthApi.ProblemAsync(wrong)).GetProperty("code").GetString().Should().Be("auth.invalid_credentials");
        }

        using var fifth = await AuthApi.LoginAsync(client, account.UserName, "Wrong-Pa55!");
        (await AuthApi.ProblemAsync(fifth)).GetProperty("code").GetString().Should().Be("auth.locked_out");

        using var correct = await AuthApi.LoginAsync(client, account.UserName, account.Password);
        correct.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        var problem = await AuthApi.ProblemAsync(correct);
        problem.GetProperty("code").GetString().Should().Be("auth.locked_out");
        problem.GetProperty("detail").GetString().Should().Be("Too many failed attempts. Try again in 15 minutes.");
    }

    [Fact]
    public async Task Login_WhenAccountIsInactive_Returns403WithTheExactSpecMessage()
    {
        var account = await AuthApi.CreateEmployeeAccountAsync(Fixture, isActive: false);
        using var client = Fixture.Api.CreateApiClient();

        using var response = await AuthApi.LoginAsync(client, account.UserName, account.Password);

        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        var problem = await AuthApi.ProblemAsync(response);
        problem.GetProperty("code").GetString().Should().Be("account.inactive");
        problem.GetProperty("detail").GetString().Should().Be("Your account is inactive. Please contact the administrator.");
    }

    [Fact]
    public async Task Login_WithWrongPasswordForAnInactiveAccount_DoesNotRevealThatItIsInactive()
    {
        var account = await AuthApi.CreateEmployeeAccountAsync(Fixture, isActive: false);
        using var client = Fixture.Api.CreateApiClient();

        using var response = await AuthApi.LoginAsync(client, account.UserName, "Wrong-Pa55!");

        (await AuthApi.ProblemAsync(response)).GetProperty("code").GetString().Should().Be("auth.invalid_credentials");
    }

    [Fact]
    public async Task Login_WithMissingFields_Returns400WithCamelCaseFieldErrors()
    {
        using var client = Fixture.Api.CreateApiClient();

        using var response = await AuthApi.PostJsonAsync(client, "/api/auth/login", new { }, accessToken: null);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        var problem = await AuthApi.ProblemAsync(response);
        problem.GetProperty("code").GetString().Should().Be("validation.failed");
        var errors = problem.GetProperty("errors");
        errors.GetProperty("userNameOrEmail")[0].GetString().Should().Be("User name or email is required.");
        errors.GetProperty("password")[0].GetString().Should().Be("Password is required.");
    }
}
