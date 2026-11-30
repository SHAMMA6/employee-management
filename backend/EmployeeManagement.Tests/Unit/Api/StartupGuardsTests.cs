using EmployeeManagement.Api.Infrastructure;
using FluentAssertions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;

namespace EmployeeManagement.Tests.Unit.Api;

/// <summary>PLAN §8 S13 / D-23: Production refuses unsafe configuration.</summary>
public sealed class StartupGuardsTests
{
    private const string StrongKey = "q8Zr1-Ky7Wn_3Lp0Xv9Tb6Hs2Jc5Mf4Dg8Ne1Ua7Ri0Ow3";

    [Fact]
    public void Development_WithShortSigningKey_IsRejected()
    {
        var errors = StartupGuards.Validate(Config(new() { ["Jwt:SigningKey"] = "too-short" }), Env(Environments.Development));

        errors.Should().ContainSingle().Which.Should().Contain("Jwt:SigningKey");
    }

    [Fact]
    public void Development_WithDemoFeaturesAndStrongKey_IsAccepted()
    {
        var configuration = Config(new()
        {
            ["Jwt:SigningKey"] = StrongKey,
            ["DemoClock:Enabled"] = "true",
            ["Seed:DemoData"] = "true",
        });

        StartupGuards.Validate(configuration, Env(Environments.Development)).Should().BeEmpty();
    }

    [Fact]
    public void Production_WithSafeConfiguration_IsAccepted()
    {
        var configuration = Config(new() { ["Jwt:SigningKey"] = StrongKey, ["Seed:AdminPassword"] = "Prod-Secret-Pa55!" });

        StartupGuards.Validate(configuration, Env(Environments.Production)).Should().BeEmpty();
    }

    [Theory]
    [InlineData("DemoClock:Enabled", "true", "DemoClock")]
    [InlineData("Seed:DemoData", "true", "Seed:DemoData")]
    [InlineData("Security:EnforceHttps", "false", "EnforceHttps")]
    [InlineData("Seed:AdminPassword", "", "Seed:AdminPassword")]
    [InlineData("Jwt:SigningKey", "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa", "too weak")]
    public void Production_WithUnsafeSetting_IsRejected(string key, string value, string expectedMessagePart)
    {
        var settings = new Dictionary<string, string?> { ["Jwt:SigningKey"] = StrongKey, ["Seed:AdminPassword"] = "Prod-Secret-Pa55!", [key] = value };

        var errors = StartupGuards.Validate(Config(settings), Env(Environments.Production));

        errors.Should().ContainSingle().Which.Should().Contain(expectedMessagePart);
    }

    [Fact]
    public void EnsureSafe_WithErrors_ThrowsListingEveryProblem()
    {
        var configuration = Config(new() { ["Jwt:SigningKey"] = StrongKey, ["DemoClock:Enabled"] = "true", ["Seed:DemoData"] = "true" });

        var act = () => StartupGuards.EnsureSafe(configuration, Env(Environments.Production));

        act.Should().Throw<InvalidOperationException>().WithMessage("*DemoClock*").WithMessage("*Seed:DemoData*");
    }

    private static IConfiguration Config(Dictionary<string, string?> settings) =>
        new ConfigurationBuilder().AddInMemoryCollection(settings).Build();

    private static IHostEnvironment Env(string name) => new TestHostEnvironment { EnvironmentName = name };

    private sealed class TestHostEnvironment : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = Environments.Production;

        public string ApplicationName { get; set; } = "EmployeeManagement.Api";

        public string ContentRootPath { get; set; } = AppContext.BaseDirectory;

        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }
}
