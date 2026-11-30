using System.Reflection;
using EmployeeManagement.Api.Controllers;
using Microsoft.AspNetCore.Mvc.ApplicationParts;
using Microsoft.AspNetCore.Mvc.Controllers;

namespace EmployeeManagement.Api.Infrastructure;

/// <summary>
/// Maps <see cref="DevClockController"/> only when <c>DemoClock:Enabled</c> is true. When disabled the route does not exist
/// at all (404), instead of existing and refusing requests (PLAN D-23).
/// </summary>
public sealed class DemoClockFeatureProvider(bool demoClockEnabled) : IApplicationFeatureProvider<ControllerFeature>
{
    public void PopulateFeature(IEnumerable<ApplicationPart> parts, ControllerFeature feature)
    {
        ArgumentNullException.ThrowIfNull(feature);

        if (!demoClockEnabled)
        {
            feature.Controllers.Remove(typeof(DevClockController).GetTypeInfo());
        }
    }
}
