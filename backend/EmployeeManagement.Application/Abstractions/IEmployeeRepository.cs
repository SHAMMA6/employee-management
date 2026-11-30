using EmployeeManagement.Domain.Employees;

namespace EmployeeManagement.Application.Abstractions;

/// <summary>Command-side access to employees. Reads for lists and details go through query services instead.</summary>
public interface IEmployeeRepository
{
    /// <summary>A tracked employee, or <see langword="null"/> when it does not exist or is soft-deleted.</summary>
    Task<Employee?> GetByIdAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>
    /// True when another employee already uses the normalized National ID. Soft-deleted employees count: their IDs stay
    /// reserved (PLAN D-07).
    /// </summary>
    Task<bool> NationalIdExistsAsync(string normalizedNationalId, Guid? excludingEmployeeId, CancellationToken cancellationToken);

    void Add(Employee employee);

    /// <summary>
    /// Uses the client's RowVersion for the optimistic-concurrency check, so a save fails if the row changed since the
    /// client read it (not just since this request loaded it).
    /// </summary>
    void UseClientRowVersion(Employee employee, byte[] rowVersion);
}
