using EmployeeManagement.Application.Common;
using EmployeeManagement.Application.Employees;

namespace EmployeeManagement.Application.Abstractions;

/// <summary>Read side for employees: no-tracking projections straight to DTOs (CQRS-lite, PLAN D-22).</summary>
public interface IEmployeeQueries
{
    /// <summary>Sorted with a whitelisted key and an ID tiebreaker, so pages are stable.</summary>
    Task<PagedResult<EmployeeListItem>> ListAsync(EmployeeListQuery query, DateOnly today, CancellationToken cancellationToken);

    Task<EmployeeDetails?> GetDetailsAsync(Guid employeeId, DateOnly today, CancellationToken cancellationToken);

    Task<MyProfile?> GetMyProfileAsync(Guid employeeId, DateOnly today, CancellationToken cancellationToken);
}
