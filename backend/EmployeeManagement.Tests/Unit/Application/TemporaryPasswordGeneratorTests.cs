using EmployeeManagement.Application.Employees;
using FluentAssertions;

namespace EmployeeManagement.Tests.Unit.Application;

public sealed class TemporaryPasswordGeneratorTests
{
    [Fact]
    public void Generate_Always_Has14CharactersFromEveryClassWithoutLookAlikes()
    {
        for (var i = 0; i < 500; i++)
        {
            var password = TemporaryPasswordGenerator.Generate();

            password.Should().HaveLength(14);
            password.Should().Match(p => p.Any(c => TemporaryPasswordGenerator.Upper.Contains(c)));
            password.Should().Match(p => p.Any(c => TemporaryPasswordGenerator.Lower.Contains(c)));
            password.Should().Match(p => p.Any(c => TemporaryPasswordGenerator.Digits.Contains(c)));
            password.Should().Match(p => p.Any(c => TemporaryPasswordGenerator.Symbols.Contains(c)));
            password.Should().NotContainAny("0", "O", "o", "1", "l", "I");
        }
    }

    [Fact]
    public void Generate_ManyTimes_DoesNotRepeat()
    {
        var passwords = Enumerable.Range(0, 1000).Select(_ => TemporaryPasswordGenerator.Generate()).ToList();

        passwords.Should().OnlyHaveUniqueItems();
    }
}
