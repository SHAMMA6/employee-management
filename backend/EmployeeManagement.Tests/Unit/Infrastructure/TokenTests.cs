using EmployeeManagement.Infrastructure.Identity;
using EmployeeManagement.Tests.Integration.Fixtures;
using FluentAssertions;
using Microsoft.Extensions.Time.Testing;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace EmployeeManagement.Tests.Unit.Infrastructure;

public sealed class TokenTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 2, 4, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task AccessToken_ContainsPlanClaimsAndIsSignedWithHs256ForFifteenMinutes()
    {
        var service = CreateService();
        var employeeId = Guid.NewGuid();
        var user = new ApplicationUser { Id = Guid.NewGuid(), UserName = "EMP-00002", Email = "e@example.com", EmployeeId = employeeId };

        var (token, expiresAtUtc) = service.CreateAccessToken(user, ["Employee"]);

        expiresAtUtc.Should().Be(Now.UtcDateTime.AddMinutes(15));
        var validation = await new JsonWebTokenHandler().ValidateTokenAsync(token, new TokenValidationParameters
        {
            ValidIssuer = "ems-api",
            ValidAudience = "ems-web",
            IssuerSigningKey = JwtTokenService.CreateSigningKey(ApiFactory.SigningKey),
            ValidateLifetime = false,
        });
        validation.IsValid.Should().BeTrue();

        var jwt = new JsonWebTokenHandler().ReadJsonWebToken(token);
        jwt.Subject.Should().Be(user.Id.ToString());
        jwt.GetClaim(AuthClaims.EmployeeId).Value.Should().Be(employeeId.ToString());
        jwt.GetClaim(AuthClaims.Role).Value.Should().Be("Employee");
        jwt.TryGetClaim(AuthClaims.MustChangePassword, out _).Should().BeFalse();
    }

    [Fact]
    public void AccessToken_ForTemporaryPassword_CarriesTheMustChangeClaim_AndNoEmployeeIdWithoutProfile()
    {
        var user = new ApplicationUser { Id = Guid.NewGuid(), UserName = "admin", Email = "a@example.com", MustChangePassword = true };

        var (token, _) = CreateService().CreateAccessToken(user, ["Admin"]);

        var jwt = new JsonWebTokenHandler().ReadJsonWebToken(token);
        jwt.GetClaim(AuthClaims.MustChangePassword).Value.Should().Be("true");
        jwt.TryGetClaim(AuthClaims.EmployeeId, out _).Should().BeFalse();
    }

    [Fact]
    public void RefreshTokenHash_IsDeterministicBase64Sha256()
    {
        var hash = RefreshTokenService.Hash("raw-token");

        hash.Should().HaveLength(RefreshToken.TokenHashLength);
        RefreshTokenService.Hash("raw-token").Should().Be(hash);
        RefreshTokenService.Hash("raw-token2").Should().NotBe(hash);
    }

    private static JwtTokenService CreateService() =>
        new(
            Microsoft.Extensions.Options.Options.Create(new JwtOptions { SigningKey = ApiFactory.SigningKey }),
            new FakeTimeProvider(Now));
}
