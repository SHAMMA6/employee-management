using System.Reflection;
using FluentAssertions;

namespace EmployeeManagement.Tests.Unit.Architecture;

/// <summary>Guards the Clean Architecture dependency rule from PLAN §4.1: Domain ← Application ← Infrastructure ← Api.</summary>
public sealed class LayerDependencyTests
{
    private const string Domain = "EmployeeManagement.Domain";
    private const string Application = "EmployeeManagement.Application";
    private const string Infrastructure = "EmployeeManagement.Infrastructure";
    private const string Api = "EmployeeManagement.Api";

    [Fact]
    public void Domain_WhenInspected_ReferencesOnlyTheBaseClassLibrary()
    {
        var references = ReferencedAssemblyNames(Domain);

        references.Should().OnlyContain(
            name => name.StartsWith("System", StringComparison.Ordinal) || name == "netstandard",
            "the Domain project must have no package or project references");
    }

    [Fact]
    public void Application_WhenInspected_DoesNotReferenceInfrastructureApiOrEfCore()
    {
        var references = ReferencedAssemblyNames(Application);

        references.Should().NotContain([Infrastructure, Api]);
        references.Should().NotContain(name => name.StartsWith("Microsoft.EntityFrameworkCore", StringComparison.Ordinal));
    }

    [Fact]
    public void Infrastructure_WhenInspected_DoesNotReferenceApi()
    {
        var references = ReferencedAssemblyNames(Infrastructure);

        references.Should().NotContain(Api);
    }

    private static List<string> ReferencedAssemblyNames(string assemblyName) =>
        Assembly.Load(new AssemblyName(assemblyName))
            .GetReferencedAssemblies()
            .Select(reference => reference.Name ?? string.Empty)
            .ToList();
}
