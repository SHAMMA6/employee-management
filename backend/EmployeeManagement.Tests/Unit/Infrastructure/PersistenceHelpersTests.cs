using EmployeeManagement.Infrastructure.Persistence.Interceptors;
using FluentAssertions;

namespace EmployeeManagement.Tests.Unit.Infrastructure;

public sealed class PersistenceHelpersTests
{
    [Theory]
    [InlineData(
        "Cannot insert duplicate key row in object 'dbo.AttendanceRecords' with unique index 'UX_Attendance_Employee_Date'. The duplicate key value is (abc, 2026-12-02).",
        "UX_Attendance_Employee_Date")]
    [InlineData(
        "Violation of UNIQUE KEY constraint 'UQ_Something'. Cannot insert duplicate key in object 'dbo.Things'.",
        "UQ_Something")]
    [InlineData("Some other database error", "unknown")]
    public void ParseConstraintName_FromSqlServerMessages_ReturnsTheIndexName(string message, string expected)
    {
        DbExceptionTranslationInterceptor.ParseConstraintName(message).Should().Be(expected);
    }

    [Fact]
    public void AuditSerialize_MasksNationalIdsAndKeepsArabicReadable()
    {
        var json = AuditTrailInterceptor.Serialize(new Dictionary<string, object?>
        {
            ["FirstName"] = "محمد",
            ["NationalId"] = "784199012345671",
            ["DateOfBirth"] = new DateOnly(1990, 1, 15),
        });

        json.Should().Contain("\"FirstName\":\"محمد\"");
        json.Should().Contain("••••••••5671").And.NotContain("784199012345671");
        json.Should().Contain("1990-01-15");
    }

    [Fact]
    public void AuditSerialize_WithNoValues_ReturnsNull()
    {
        AuditTrailInterceptor.Serialize(new Dictionary<string, object?>()).Should().BeNull();
        AuditTrailInterceptor.Serialize(null).Should().BeNull();
    }
}
