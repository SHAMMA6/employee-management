using EmployeeManagement.Domain.Shared;
using FluentAssertions;

namespace EmployeeManagement.Tests.Unit.Domain;

public sealed class NationalIdMaskerTests
{
    [Theory]
    [InlineData("784-1990-1234567-1", "784199012345671")]
    [InlineData("  784 1990 1234567 1  ", "784199012345671")]
    [InlineData("ab12-cd34", "AB12CD34")]
    public void Normalize_WithSpacesHyphensOrLowerCase_ReturnsCanonicalForm(string input, string expected)
    {
        NationalIdMasker.Normalize(input).Should().Be(expected);
    }

    [Fact]
    public void Mask_WithAFullId_ShowsOnlyTheLastFourCharacters()
    {
        NationalIdMasker.Mask("784-1990-1234567-1").Should().Be("••••••••5671");
    }

    [Theory]
    [InlineData("1234")]
    [InlineData("12")]
    public void Mask_WithFourOrFewerCharacters_HidesEverything(string input)
    {
        NationalIdMasker.Mask(input).Should().Be("••••••••");
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Mask_WithNoValue_ReturnsEmpty(string? input)
    {
        NationalIdMasker.Mask(input).Should().BeEmpty();
    }

    [Fact]
    public void Mask_NeverContainsTheLeadingDigits()
    {
        var masked = NationalIdMasker.Mask("784199012345671");

        masked.Should().NotContain("7841990");
    }
}
