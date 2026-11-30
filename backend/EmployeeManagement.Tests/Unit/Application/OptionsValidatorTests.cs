using EmployeeManagement.Application.Options;
using FluentAssertions;

namespace EmployeeManagement.Tests.Unit.Application;

public sealed class OptionsValidatorTests
{
    [Fact]
    public void AttendanceOptions_WithPlanDefaults_AreValid()
    {
        new AttendanceOptionsValidator().Validate(null, ValidAttendance()).Succeeded.Should().BeTrue();
    }

    [Fact]
    public void AttendanceOptions_WithUnknownTimeZone_FailValidation()
    {
        var options = ValidAttendance();
        options.TimeZoneId = "Mars/Olympus_Mons";

        var result = new AttendanceOptionsValidator().Validate(null, options);

        result.Failed.Should().BeTrue();
        result.FailureMessage.Should().Contain("time zone");
    }

    [Fact]
    public void AttendanceOptions_WithWindowEndBeforeStart_FailValidation()
    {
        var options = ValidAttendance();
        options.CheckInWindowStart = new TimeOnly(9, 30);

        new AttendanceOptionsValidator().Validate(null, options).Failed.Should().BeTrue();
    }

    [Fact]
    public void AttendanceOptions_WithLateThresholdOutsideWindow_FailValidation()
    {
        var options = ValidAttendance();
        options.LateAfter = new TimeOnly(9, 30);

        new AttendanceOptionsValidator().Validate(null, options).Failed.Should().BeTrue();
    }

    [Fact]
    public void AttendanceOptions_WithoutWorkingDays_FailValidation()
    {
        var options = ValidAttendance();
        options.WorkingDays.Clear();

        new AttendanceOptionsValidator().Validate(null, options).Failed.Should().BeTrue();
    }

    [Fact]
    public void AttendanceOptions_ToCheckInWindow_UsesTheConfiguredTimes()
    {
        var window = ValidAttendance().ToCheckInWindow();

        window.Start.Should().Be(new TimeOnly(7, 30));
        window.End.Should().Be(new TimeOnly(9, 0));
        window.LateAfter.Should().Be(new TimeOnly(8, 30));
    }

    [Fact]
    public void EmployeeOptions_WithDefaults_AreValid()
    {
        new EmployeeOptionsValidator().Validate(null, new EmployeeOptions()).Succeeded.Should().BeTrue();
    }

    [Theory]
    [InlineData("[unclosed", "AE", 18, 100)]
    [InlineData("^[A-Z0-9]{5,20}$", "uae", 18, 100)]
    [InlineData("^[A-Z0-9]{5,20}$", "AE", 60, 18)]
    public void EmployeeOptions_WithInvalidValues_FailValidation(string pattern, string region, int minimumAge, int maximumAge)
    {
        var options = new EmployeeOptions
        {
            NationalIdPattern = pattern,
            DefaultPhoneRegion = region,
            MinimumAge = minimumAge,
            MaximumAge = maximumAge,
        };

        new EmployeeOptionsValidator().Validate(null, options).Failed.Should().BeTrue();
    }

    [Fact]
    public void SignatureOptions_WithDefaults_AreValid()
    {
        new SignatureOptionsValidator().Validate(null, new SignatureOptions()).Succeeded.Should().BeTrue();
    }

    [Fact]
    public void SignatureOptions_WithZeroSizeOrEmptyPath_FailValidation()
    {
        var options = new SignatureOptions { MaxBytes = 0, StoragePath = " " };

        var result = new SignatureOptionsValidator().Validate(null, options);

        result.Failures.Should().HaveCount(2);
    }

    private static AttendanceOptions ValidAttendance() => new()
    {
        WorkingDays = [DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday, DayOfWeek.Thursday, DayOfWeek.Friday],
    };
}
