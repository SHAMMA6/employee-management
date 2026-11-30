using EmployeeManagement.Application.Abstractions;

namespace EmployeeManagement.Tests.Integration.Fixtures;

/// <summary>A controllable <see cref="ICurrentUser"/> for persistence tests (no HTTP request involved).</summary>
public sealed class TestCurrentUser : ICurrentUser
{
    private string[] _roles = [];

    public bool IsAuthenticated => UserId is not null;

    public Guid? UserId { get; private set; }

    public Guid? EmployeeId { get; private set; }

    public IReadOnlyCollection<string> Roles => _roles;

    public string? IpAddress => IsAuthenticated ? "203.0.113.10" : null;

    public bool IsInRole(string role) => _roles.Contains(role, StringComparer.Ordinal);

    public void SignInAs(Guid userId, Guid? employeeId = null, params string[] roles)
    {
        UserId = userId;
        EmployeeId = employeeId;
        _roles = roles;
    }

    public void SignOut()
    {
        UserId = null;
        EmployeeId = null;
        _roles = [];
    }
}
