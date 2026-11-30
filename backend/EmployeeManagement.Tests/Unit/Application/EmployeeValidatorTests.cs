using EmployeeManagement.Application.Abstractions;
using EmployeeManagement.Application.Employees;
using EmployeeManagement.Application.Options;
using EmployeeManagement.Domain.Employees;
using FluentAssertions;
using Moq;

namespace EmployeeManagement.Tests.Unit.Application;

/// <summary>PLAN §7.1 field rules (server-side; Angular mirrors them).</summary>
public sealed class EmployeeValidatorTests
{
    private static readonly DateOnly Today = new(2026, 12, 2);

    [Theory]
    [InlineData("محمد")]
    [InlineData("عبد الله")]
    [InlineData("O'Neil")]
    [InlineData("Jean-Luc")]
    [InlineData("José")]
    [InlineData("St. John")]
    public void Name_WithUnicodeLettersAndAllowedPunctuation_IsValid(string name)
    {
        Validate(Valid() with { FirstName = name }).Errors.Should().NotContain(e => e.PropertyName == "FirstName");
    }

    [Theory]
    [InlineData("", "required")]
    [InlineData("A", "2 to 50")]
    [InlineData("Sara2", "letters")]
    [InlineData("-Sara", "letters")]
    [InlineData("<script>", "letters")]
    public void Name_WithInvalidValue_IsRejected(string name, string messagePart)
    {
        Validate(Valid() with { LastName = name }).Errors.Should().ContainSingle(e => e.PropertyName == "LastName")
            .Which.ErrorMessage.Should().Contain(messagePart);
    }

    [Theory]
    [InlineData("050 123 4567")]
    [InlineData("+971 50 123 4567")]
    [InlineData("00971501234567")]
    public void Phone_InCommonFormats_IsValidAndNormalizesToE164(string phone)
    {
        Validate(Valid() with { PhoneNumber = phone }).IsValid.Should().BeTrue();
        PhoneNumberNormalizer.TryNormalize(phone, "AE", out var e164).Should().BeTrue();
        e164.Should().Be("+971501234567");
    }

    [Theory]
    [InlineData("12345")]
    [InlineData("abcdefghij")]
    [InlineData("+971 12")]
    public void Phone_Invalid_IsRejected(string phone)
    {
        Validate(Valid() with { PhoneNumber = phone }).Errors.Should().ContainSingle(e => e.PropertyName == "PhoneNumber");
    }

    [Theory]
    [InlineData("784-1990-1234567-1")]
    [InlineData("784 1990 1234567 1")]
    [InlineData("ab12345")]
    public void NationalId_WithSpacesHyphensOrLowerCase_IsValid(string nationalId)
    {
        Validate(Valid() with { NationalId = nationalId }).IsValid.Should().BeTrue();
    }

    [Theory]
    [InlineData("1234")]
    [InlineData("784_1990")]
    [InlineData("123456789012345678901")]
    public void NationalId_WithBadFormat_IsRejected(string nationalId)
    {
        Validate(Valid() with { NationalId = nationalId }).Errors.Should().ContainSingle(e => e.PropertyName == "NationalId");
    }

    [Theory]
    [InlineData("2008-12-02", true)]  // 18 today
    [InlineData("2008-12-03", false)] // 18 tomorrow
    [InlineData("1926-12-02", true)]  // 100 today
    [InlineData("1925-12-01", false)] // 101
    [InlineData("2027-01-01", false)] // future
    public void DateOfBirth_AgeMustBe18To100(string dateOfBirth, bool expectedValid)
    {
        var result = Validate(Valid() with { DateOfBirth = DateOnly.Parse(dateOfBirth, System.Globalization.CultureInfo.InvariantCulture) });

        result.Errors.Any(e => e.PropertyName == "DateOfBirth").Should().Be(!expectedValid);
    }

    [Theory]
    [InlineData("not-an-email")]
    [InlineData("sara@localhost")]
    [InlineData("sara@@example.com")]
    public void Email_Invalid_IsRejected(string email)
    {
        Validate(Valid() with { Email = email }).Errors.Should().ContainSingle(e => e.PropertyName == "Email");
    }

    [Fact]
    public void Update_WithMalformedRowVersion_IsRejected()
    {
        var request = new UpdateEmployeeRequest("Sara", "Ahmed", "sara@example.com", "0501234567", "784199012345671", new DateOnly(1990, 1, 15), EmployeeRole.Employee, "%%%");

        var result = new UpdateEmployeeRequestValidator(Microsoft.Extensions.Options.Options.Create(new EmployeeOptions()), Clock()).Validate(request);

        result.Errors.Should().ContainSingle(e => e.PropertyName == "RowVersion");
    }

    [Theory]
    [InlineData(null, true)]
    [InlineData("lastName", true)]
    [InlineData("LASTNAME", true)]
    [InlineData("createdAtUtc", true)]
    [InlineData("passwordHash", false)]
    [InlineData("lastName; DROP TABLE Employees", false)]
    public void ListQuery_SortBy_MustBeWhitelisted(string? sortBy, bool expectedValid)
    {
        new EmployeeListQueryValidator().Validate(new EmployeeListQuery(SortBy: sortBy)).IsValid.Should().Be(expectedValid);
    }

    private static CreateEmployeeRequest Valid() =>
        new("Sara", "Ahmed", "sara.ahmed@example.com", "+971501234567", "784-1990-1234567-1", new DateOnly(1990, 1, 15), EmployeeRole.Employee);

    private static FluentValidation.Results.ValidationResult Validate(CreateEmployeeRequest request) =>
        new CreateEmployeeRequestValidator(Microsoft.Extensions.Options.Options.Create(new EmployeeOptions()), Clock()).Validate(request);

    private static IBusinessClock Clock()
    {
        var clock = new Mock<IBusinessClock>();
        clock.Setup(c => c.Now()).Returns(new BusinessNow(default, default, Today, new TimeOnly(8, 0)));
        return clock.Object;
    }
}
