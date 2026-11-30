namespace EmployeeManagement.Application.Abstractions;

/// <summary>
/// The caller, read from token claims. Self-service features take the employee ID from here only, never from the request
/// (PLAN §6.1, IDOR prevention).
/// </summary>
public interface ICurrentUser
{
    bool IsAuthenticated { get; }

    Guid? UserId { get; }

    Guid? EmployeeId { get; }

    IReadOnlyCollection<string> Roles { get; }

    string? IpAddress { get; }

    bool IsInRole(string role);
}
