using EmployeeManagement.Domain.Shared;
using FluentAssertions;

namespace EmployeeManagement.Tests.Unit.Domain;

public sealed class AgeCalculatorTests
{
    [Fact]
    public void CalculateAge_OnTheBirthday_CountsTheNewYear()
    {
        AgeCalculator.CalculateAge(new DateOnly(2008, 11, 30), new DateOnly(2026, 11, 30)).Should().Be(18);
    }

    [Fact]
    public void CalculateAge_TheDayBeforeTheBirthday_DoesNotCountTheNewYear()
    {
        AgeCalculator.CalculateAge(new DateOnly(2008, 12, 1), new DateOnly(2026, 11, 30)).Should().Be(17);
    }

    [Theory]
    [InlineData("2026-02-28", 17)] // non-leap year: not yet 18 on 28 February
    [InlineData("2026-03-01", 18)] // ...but 18 on 1 March
    [InlineData("2028-02-29", 20)] // leap year: the birthday exists
    public void CalculateAge_ForA29FebruaryBirthday_HandlesNonLeapYears(string today, int expectedAge)
    {
        var age = AgeCalculator.CalculateAge(
            new DateOnly(2008, 2, 29),
            DateOnly.Parse(today, System.Globalization.CultureInfo.InvariantCulture));

        age.Should().Be(expectedAge);
    }

    [Fact]
    public void CalculateAge_WithFutureDateOfBirth_Throws()
    {
        var act = () => AgeCalculator.CalculateAge(new DateOnly(2027, 1, 1), new DateOnly(2026, 11, 30));

        act.Should().Throw<ArgumentOutOfRangeException>();
    }
}
