using System.Security.Claims;
using EmployeeManagement.Application.Abstractions;

namespace EmployeeManagement.Api.Infrastructure;

/// <summary>
/// <see cref="ICurrentUser"/> from the request's claims: <c>sub</c> (user ID), <c>employee_id</c> and roles. Outside a
/// request (startup, seeding) it reports an anonymous caller.
/// </summary>
public sealed class CurrentUser(IHttpContextAccessor httpContextAccessor) : ICurrentUser
{
    public const string EmployeeIdClaim = "employee_id";
    private const string SubjectClaim = "sub";
    private const string RoleClaim = "role";

    private ClaimsPrincipal? Principal => httpContextAccessor.HttpContext?.User;

    public bool IsAuthenticated => Principal?.Identity?.IsAuthenticated == true;

    public Guid? UserId => ReadGuid(SubjectClaim) ?? ReadGuid(ClaimTypes.NameIdentifier);

    public Guid? EmployeeId => ReadGuid(EmployeeIdClaim);

    public IReadOnlyCollection<string> Roles =>
        Principal?.Claims
            .Where(c => c.Type is ClaimTypes.Role or RoleClaim)
            .Select(c => c.Value)
            .Distinct(StringComparer.Ordinal)
            .ToArray() ?? [];

    public string? IpAddress => httpContextAccessor.HttpContext?.Connection.RemoteIpAddress?.ToString();

    public bool IsInRole(string role) => Roles.Contains(role, StringComparer.Ordinal);

    private Guid? ReadGuid(string claimType) =>
        IsAuthenticated && Guid.TryParse(Principal!.FindFirst(claimType)?.Value, out var value) ? value : null;
}
