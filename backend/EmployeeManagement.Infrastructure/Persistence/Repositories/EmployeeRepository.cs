using EmployeeManagement.Application.Abstractions;
using EmployeeManagement.Domain.Employees;
using Microsoft.EntityFrameworkCore;

namespace EmployeeManagement.Infrastructure.Persistence.Repositories;

internal sealed class EmployeeRepository(AppDbContext dbContext) : IEmployeeRepository
{
    public Task<Employee?> GetByIdAsync(Guid id, CancellationToken cancellationToken) =>
        dbContext.Employees.FirstOrDefaultAsync(e => e.Id == id, cancellationToken);

    public Task<bool> NationalIdExistsAsync(string normalizedNationalId, Guid? excludingEmployeeId, CancellationToken cancellationToken) =>
        dbContext.Employees
            .IgnoreQueryFilters() // soft-deleted employees keep their National ID reserved (PLAN D-07)
            .AnyAsync(e => e.NationalId == normalizedNationalId && e.Id != excludingEmployeeId, cancellationToken);

    public void Add(Employee employee) => dbContext.Employees.Add(employee);

    public void UseClientRowVersion(Employee employee, byte[] rowVersion) =>
        dbContext.Entry(employee).Property(e => e.RowVersion).OriginalValue = rowVersion;
}
