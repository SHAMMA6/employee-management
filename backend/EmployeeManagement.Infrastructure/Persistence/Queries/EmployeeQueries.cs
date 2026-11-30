using System.Linq.Expressions;
using EmployeeManagement.Application.Abstractions;
using EmployeeManagement.Application.Common;
using EmployeeManagement.Application.Employees;
using EmployeeManagement.Application.Options;
using EmployeeManagement.Domain.Employees;
using EmployeeManagement.Domain.Shared;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace EmployeeManagement.Infrastructure.Persistence.Queries;

/// <summary>
/// No-tracking projections for the employee screens (PLAN §4.2). Sorting uses only whitelisted keys plus an ID tiebreaker
/// (PLAN §8 S10); age and National ID masking are computed in memory from the selected columns.
/// </summary>
internal sealed class EmployeeQueries(AppDbContext dbContext, IOptions<EmployeeOptions> options) : IEmployeeQueries
{
    private static readonly string AdminRole = nameof(EmployeeRole.Admin);

    public async Task<PagedResult<EmployeeListItem>> ListAsync(EmployeeListQuery query, DateOnly today, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        var page = Math.Max(1, query.Page);
        var pageSize = Math.Clamp(query.PageSize, 1, PagedRequest.MaxPageSize);

        var rows = Rows();
        if (query.Status is { } status)
        {
            var active = status == EmployeeStatusFilter.Active;
            rows = rows.Where(r => r.IsActive == active);
        }

        if (query.Role is { } role)
        {
            var admin = role == EmployeeRole.Admin;
            rows = rows.Where(r => r.IsAdmin == admin);
        }

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            rows = ApplySearch(rows, query.Search.Trim());
        }

        var totalCount = await rows.CountAsync(cancellationToken);
        var items = await ApplySort(rows, EmployeeSort.Resolve(query.SortBy), query.SortDirection == SortDirection.Desc)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        return new PagedResult<EmployeeListItem>(items.Select(r => ToListItem(r, today)).ToList(), page, pageSize, totalCount);
    }

    public async Task<EmployeeDetails?> GetDetailsAsync(Guid employeeId, DateOnly today, CancellationToken cancellationToken)
    {
        var row = await Rows().FirstOrDefaultAsync(r => r.Id == employeeId, cancellationToken);
        if (row is null)
        {
            return null;
        }

        var item = ToListItem(row, today);
        return new EmployeeDetails(
            item.Id,
            item.EmployeeNumber,
            item.FirstName,
            item.LastName,
            item.FullName,
            item.Email,
            item.PhoneNumber,
            item.MaskedNationalId,
            item.Age,
            item.Role,
            item.IsActive,
            item.HasSignature,
            item.CreatedAtUtc,
            row.UserName ?? string.Empty,
            row.NationalId,
            row.DateOfBirth,
            row.UpdatedAtUtc,
            RowVersionCodec.Encode(row.RowVersion));
    }

    public async Task<MyProfile?> GetMyProfileAsync(Guid employeeId, DateOnly today, CancellationToken cancellationToken)
    {
        var row = await Rows().FirstOrDefaultAsync(r => r.Id == employeeId, cancellationToken);
        return row is null
            ? null
            : new MyProfile(
                row.Id,
                row.EmployeeNumber,
                row.FirstName,
                row.LastName,
                $"{row.FirstName} {row.LastName}",
                row.Email ?? string.Empty,
                row.PhoneNumber,
                NationalIdMasker.Mask(row.NationalId),
                row.DateOfBirth,
                AgeOn(row.DateOfBirth, today),
                row.SignaturePath is not null,
                CanUploadSignature: row.SignaturePath is null);
    }

    /// <summary>Every whitelisted key maps to an expression; anything else is a programming error (validated earlier).</summary>
    internal static IOrderedQueryable<EmployeeRow> ApplySort(IQueryable<EmployeeRow> rows, string sortKey, bool descending)
    {
        var ordered = sortKey switch
        {
            EmployeeSort.EmployeeNumber => By(rows, r => r.EmployeeNumber, descending),
            EmployeeSort.FirstName => ThenBy(By(rows, r => r.FirstName, descending), r => r.LastName, descending),
            EmployeeSort.LastName => ThenBy(By(rows, r => r.LastName, descending), r => r.FirstName, descending),
            EmployeeSort.Email => By(rows, r => r.Email, descending),
            EmployeeSort.PhoneNumber => By(rows, r => r.PhoneNumber, descending),
            EmployeeSort.DateOfBirth => By(rows, r => r.DateOfBirth, descending),
            EmployeeSort.CreatedAtUtc => By(rows, r => r.CreatedAtUtc, descending),
            EmployeeSort.IsActive => By(rows, r => r.IsActive, descending),
            _ => throw new ArgumentOutOfRangeException(nameof(sortKey), sortKey, "Unsupported sort key."),
        };

        // Tiebreaker: equal keys (e.g. 25 employees with the same last name) still page deterministically.
        return ordered.ThenBy(r => r.Id);
    }

    private IQueryable<EmployeeRow> Rows()
    {
        var adminUserIds =
            from userRole in dbContext.UserRoles
            join role in dbContext.Roles on userRole.RoleId equals role.Id
            where role.Name == AdminRole
            select userRole.UserId;

        return
            from employee in dbContext.Employees.AsNoTracking()
            join user in dbContext.Users.AsNoTracking() on (Guid?)employee.Id equals user.EmployeeId into accounts
            from user in accounts.DefaultIfEmpty()
            select new EmployeeRow
            {
                Id = employee.Id,
                EmployeeNumber = employee.EmployeeNumber,
                FirstName = employee.FirstName,
                LastName = employee.LastName,
                Email = user != null ? user.Email : null,
                UserName = user != null ? user.UserName : null,
                PhoneNumber = employee.PhoneNumber,
                NationalId = employee.NationalId,
                DateOfBirth = employee.DateOfBirth,
                IsAdmin = user != null && adminUserIds.Contains(user.Id),
                IsActive = employee.IsActive,
                SignaturePath = employee.SignaturePath,
                CreatedAtUtc = employee.CreatedAtUtc,
                UpdatedAtUtc = employee.UpdatedAtUtc,
                RowVersion = employee.RowVersion,
            };
    }

    /// <summary>Partial match on name, number, email and phone; exact match on the normalized National ID.</summary>
    private IQueryable<EmployeeRow> ApplySearch(IQueryable<EmployeeRow> rows, string term)
    {
        var nationalId = NationalIdMasker.Normalize(term);
        var phone = PhoneNumberNormalizer.TryNormalize(term, options.Value.DefaultPhoneRegion, out var e164) ? e164 : term;

        return rows.Where(r =>
            r.FirstName.Contains(term)
            || r.LastName.Contains(term)
            || (r.FirstName + " " + r.LastName).Contains(term)
            || r.EmployeeNumber.Contains(term)
            || (r.Email != null && r.Email.Contains(term))
            || r.PhoneNumber.Contains(phone)
            || r.NationalId == nationalId);
    }

    private static EmployeeListItem ToListItem(EmployeeRow row, DateOnly today) =>
        new(
            row.Id,
            row.EmployeeNumber,
            row.FirstName,
            row.LastName,
            $"{row.FirstName} {row.LastName}",
            row.Email ?? string.Empty,
            row.PhoneNumber,
            NationalIdMasker.Mask(row.NationalId),
            AgeOn(row.DateOfBirth, today),
            row.IsAdmin ? EmployeeRole.Admin : EmployeeRole.Employee,
            row.IsActive,
            row.SignaturePath is not null,
            row.CreatedAtUtc);

    private static int AgeOn(DateOnly dateOfBirth, DateOnly today) =>
        dateOfBirth > today ? 0 : AgeCalculator.CalculateAge(dateOfBirth, today);

    private static IOrderedQueryable<EmployeeRow> By<TKey>(IQueryable<EmployeeRow> rows, Expression<Func<EmployeeRow, TKey>> key, bool descending) =>
        descending ? rows.OrderByDescending(key) : rows.OrderBy(key);

    private static IOrderedQueryable<EmployeeRow> ThenBy<TKey>(IOrderedQueryable<EmployeeRow> rows, Expression<Func<EmployeeRow, TKey>> key, bool descending) =>
        descending ? rows.ThenByDescending(key) : rows.ThenBy(key);
}

/// <summary>Flat projection used for filtering, sorting and paging before mapping to DTOs.</summary>
internal sealed class EmployeeRow
{
    public Guid Id { get; init; }

    public string EmployeeNumber { get; init; } = string.Empty;

    public string FirstName { get; init; } = string.Empty;

    public string LastName { get; init; } = string.Empty;

    public string? Email { get; init; }

    public string? UserName { get; init; }

    public string PhoneNumber { get; init; } = string.Empty;

    public string NationalId { get; init; } = string.Empty;

    public DateOnly DateOfBirth { get; init; }

    public bool IsAdmin { get; init; }

    public bool IsActive { get; init; }

    public string? SignaturePath { get; init; }

    public DateTime CreatedAtUtc { get; init; }

    public DateTime? UpdatedAtUtc { get; init; }

    public byte[] RowVersion { get; init; } = [];
}
