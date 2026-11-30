using System.Reflection;
using EmployeeManagement.Api.Controllers;
using EmployeeManagement.Api.Infrastructure;
using EmployeeManagement.Application.Common;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc.Controllers;

namespace EmployeeManagement.Tests.Unit.Api;

public sealed class ApiPlatformUnitTests
{
    [Theory]
    [InlineData(ErrorType.Validation, 400)]
    [InlineData(ErrorType.Unauthorized, 401)]
    [InlineData(ErrorType.Forbidden, 403)]
    [InlineData(ErrorType.NotFound, 404)]
    [InlineData(ErrorType.Conflict, 409)]
    [InlineData(ErrorType.PayloadTooLarge, 413)]
    [InlineData(ErrorType.BusinessRule, 422)]
    public void StatusFor_EachErrorType_MapsToThePlanStatus(ErrorType type, int expectedStatus)
    {
        ApiProblems.StatusFor(type).Should().Be(expectedStatus);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, true)]
    public void DemoClockFeatureProvider_MapsTheControllerOnlyWhenEnabled(bool enabled, bool expectMapped)
    {
        var feature = new ControllerFeature();
        feature.Controllers.Add(typeof(DevClockController).GetTypeInfo());
        feature.Controllers.Add(typeof(AuthController).GetTypeInfo());

        new DemoClockFeatureProvider(enabled).PopulateFeature([], feature);

        feature.Controllers.Contains(typeof(DevClockController).GetTypeInfo()).Should().Be(expectMapped);
        feature.Controllers.Should().Contain(typeof(AuthController).GetTypeInfo());
    }
}
