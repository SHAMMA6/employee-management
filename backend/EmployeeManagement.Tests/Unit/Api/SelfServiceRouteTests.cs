using System.Reflection;
using EmployeeManagement.Api.Controllers;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc.Routing;

namespace EmployeeManagement.Tests.Unit.Api;

/// <summary>
/// Spec §12 "Employees cannot retrieve another employee's data": no self-service action can even receive an employee ID; it
/// always comes from the token (PLAN §10.1).
/// </summary>
public sealed class SelfServiceRouteTests
{
    [Fact]
    public void MeControllerActions_AcceptNoIdParameter()
    {
        var parameters = typeof(MeController).GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
            .Where(m => m.GetCustomAttributes<HttpMethodAttribute>().Any())
            .SelectMany(m => m.GetParameters());

        parameters.Should().NotContain(p => p.ParameterType == typeof(Guid) || p.ParameterType == typeof(Guid?));
        parameters.Should().NotContain(p => p.Name!.Contains("employee", StringComparison.OrdinalIgnoreCase));
    }

    [Theory]
    [InlineData(nameof(AttendanceController.CheckIn))]
    [InlineData(nameof(AttendanceController.CheckOut))]
    public void CheckInAndOut_AcceptNothingButCancellation(string action)
    {
        var method = typeof(AttendanceController).GetMethod(action)!;

        method.GetParameters().Should().ContainSingle().Which.ParameterType.Should().Be(typeof(CancellationToken));
    }
}
