using EmployeeManagement.Domain.Common;
using EmployeeManagement.Domain.Employees;
using FluentAssertions;

namespace EmployeeManagement.Tests.Unit.Domain;

public sealed class EmployeeTests
{
    private static readonly DateTime NowUtc = new(2026, 11, 30, 6, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void Create_WithValidDetails_TrimsNamesNormalizesNationalIdAndIsActive()
    {
        var employee = NewEmployee();

        employee.FirstName.Should().Be("محمد");
        employee.LastName.Should().Be("Al-Hashimi");
        employee.NationalId.Should().Be("784199012345671");
        employee.IsActive.Should().BeTrue();
        employee.IsDeleted.Should().BeFalse();
        employee.HasSignature.Should().BeFalse();
        employee.FullName.Should().Be("محمد Al-Hashimi");
    }

    [Theory]
    [InlineData("")]
    [InlineData(" A ")]
    [InlineData("ThisNameIsWayTooLongToBeAcceptedByTheDomainModelXYZ")]
    public void Create_WithInvalidFirstName_Throws(string firstName)
    {
        var act = () => Employee.Create(firstName, "Smith", "+971501234567", "784199012345671", new DateOnly(1990, 1, 1));

        act.Should().Throw<DomainException>();
    }

    [Fact]
    public void Create_WithoutDateOfBirth_Throws()
    {
        var act = () => Employee.Create("Sara", "Smith", "+971501234567", "784199012345671", default);

        act.Should().Throw<DomainException>();
    }

    [Fact]
    public void Deactivate_ThenActivate_TogglesIsActive()
    {
        var employee = NewEmployee();

        employee.Deactivate();
        employee.IsActive.Should().BeFalse();

        employee.Activate();
        employee.IsActive.Should().BeTrue();
    }

    [Fact]
    public void SoftDelete_MarksDeletedInactiveAndStampsWhoAndWhen()
    {
        var employee = NewEmployee();
        var adminId = Guid.NewGuid();

        employee.SoftDelete(adminId, NowUtc);

        employee.IsDeleted.Should().BeTrue();
        employee.IsActive.Should().BeFalse();
        employee.DeletedByUserId.Should().Be(adminId);
        employee.DeletedAtUtc.Should().Be(NowUtc);
    }

    [Fact]
    public void SoftDelete_WhenAlreadyDeleted_ThrowsAndBlocksFurtherChanges()
    {
        var employee = NewEmployee();
        employee.SoftDelete(Guid.NewGuid(), NowUtc);

        employee.Invoking(e => e.SoftDelete(Guid.NewGuid(), NowUtc)).Should().Throw<DomainException>();
        employee.Invoking(e => e.Activate()).Should().Throw<DomainException>();
    }

    [Fact]
    public void SoftDelete_WithNonUtcTimestamp_Throws()
    {
        var employee = NewEmployee();

        employee.Invoking(e => e.SoftDelete(Guid.NewGuid(), DateTime.SpecifyKind(NowUtc, DateTimeKind.Local)))
            .Should().Throw<DomainException>();
    }

    [Fact]
    public void SetSignature_ThenReplace_ReturnsThePreviousKeyForCleanup()
    {
        var employee = NewEmployee();

        employee.SetSignature("a.png").Should().BeNull();
        employee.SetSignature("b.png").Should().Be("a.png");
        employee.HasSignature.Should().BeTrue();
        employee.SignaturePath.Should().Be("b.png");
    }

    [Fact]
    public void RemoveSignature_ReturnsTheRemovedKey()
    {
        var employee = NewEmployee();
        employee.SetSignature("a.png");

        employee.RemoveSignature().Should().Be("a.png");
        employee.HasSignature.Should().BeFalse();
    }

    [Fact]
    public void UpdateDetails_ReplacesProfileFields()
    {
        var employee = NewEmployee();

        employee.UpdateDetails("Sara", "O'Neil", "+971551112233", "abc-12345", new DateOnly(1995, 5, 5));

        employee.FullName.Should().Be("Sara O'Neil");
        employee.PhoneNumber.Should().Be("+971551112233");
        employee.NationalId.Should().Be("ABC12345");
        employee.DateOfBirth.Should().Be(new DateOnly(1995, 5, 5));
    }

    private static Employee NewEmployee() =>
        Employee.Create("  محمد ", "Al-Hashimi", "+971501234567", "784-1990-1234567-1", new DateOnly(1990, 1, 15));
}
