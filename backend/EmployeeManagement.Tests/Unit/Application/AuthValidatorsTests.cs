using EmployeeManagement.Application.Auth;
using FluentAssertions;

namespace EmployeeManagement.Tests.Unit.Application;

public sealed class AuthValidatorsTests
{
    [Fact]
    public void Login_WithUserNameAndPassword_IsValid()
    {
        new LoginRequestValidator().Validate(new LoginRequest("EMP-00002", "Any-Pa55!")).IsValid.Should().BeTrue();
    }

    [Fact]
    public void Login_WithNullFields_ReportsBothFieldsWithoutThrowing()
    {
        var result = new LoginRequestValidator().Validate(new LoginRequest(null!, null!));

        result.Errors.Select(e => e.PropertyName).Should().BeEquivalentTo(["UserNameOrEmail", "Password"]);
    }

    [Theory]
    [InlineData("Sh0rt!", "at least 8")]
    [InlineData("alllowercase1!", "upper-case")]
    [InlineData("ALLUPPERCASE1!", "lower-case")]
    [InlineData("NoDigitsHere!", "digit")]
    [InlineData("NoSymbols123", "symbol")]
    [InlineData("Current-Pa55!", "different")]
    public void ChangePassword_WithWeakOrReusedPassword_IsRejected(string newPassword, string expectedMessagePart)
    {
        var result = new ChangePasswordRequestValidator().Validate(new ChangePasswordRequest("Current-Pa55!", newPassword));

        result.IsValid.Should().BeFalse();
        result.Errors.Should().ContainSingle(e => e.PropertyName == "NewPassword")
            .Which.ErrorMessage.Should().Contain(expectedMessagePart);
    }

    [Fact]
    public void ChangePassword_WithStrongNewPassword_IsValid()
    {
        new ChangePasswordRequestValidator().Validate(new ChangePasswordRequest("Current-Pa55!", "Brand-New-Pa55!"))
            .IsValid.Should().BeTrue();
    }

    [Fact]
    public void ChangePassword_WithNullNewPassword_DoesNotThrow()
    {
        new ChangePasswordRequestValidator().Validate(new ChangePasswordRequest("Current-Pa55!", null!))
            .Errors.Should().ContainSingle(e => e.PropertyName == "NewPassword");
    }
}
