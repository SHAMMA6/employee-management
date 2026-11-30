using EmployeeManagement.Application.Abstractions;
using EmployeeManagement.Application.Audit;
using EmployeeManagement.Application.Common;
using EmployeeManagement.Application.Dashboard;
using EmployeeManagement.Application.Options;
using EmployeeManagement.Domain.Auditing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace EmployeeManagement.Infrastructure.Persistence.Queries;

/// <summary>
/// Loads the active employees' records for the dashboard window (at most six weeks) and lets the pure
/// <see cref="DashboardCalculator"/> do the arithmetic, so the numbers are unit-tested on a known fixture.
/// </summary>
internal sealed class DashboardQueries(AppDbContext dbContext, IBusinessClock clock, IOptions<AttendanceOptions> options) : IDashboardQueries
{
    public async Task<DashboardSummary> GetSummaryAsync(CancellationToken cancellationToken)
    {
        var today = clock.Now().Date;
        var weekStartsOn = options.Value.WeekStartsOn;
        var firstDate = DashboardCalculator.FirstDateNeeded(today, weekStartsOn);

        var totalActive = await dbContext.Employees.CountAsync(e => e.IsActive, cancellationToken);
        var records = await (
                from record in dbContext.AttendanceRecords.AsNoTracking()
                join employee in dbContext.Employees.AsNoTracking() on record.EmployeeId equals employee.Id
                where employee.IsActive && record.AttendanceDate >= firstDate && record.AttendanceDate <= today
                select new DashboardRecord(record.EmployeeId, record.AttendanceDate, record.Status, record.WorkedMinutes, record.CheckOutAtUtc != null))
            .ToListAsync(cancellationToken);

        return DashboardCalculator.Build(today, weekStartsOn, totalActive, records);
    }
}

/// <summary>Audit log list with field-level changes (values were masked when written).</summary>
internal sealed class AuditLogQueries(AppDbContext dbContext, IBusinessClock clock) : IAuditLogQueries
{
    public async Task<PagedResult<AuditLogItem>> ListAsync(AuditLogQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);

        var rows =
            from log in dbContext.AuditLogs.AsNoTracking()
            join user in dbContext.Users.AsNoTracking() on log.UserId equals (Guid?)user.Id into users
            from user in users.DefaultIfEmpty()
            select new AuditRow
            {
                Id = log.Id,
                UserId = log.UserId,
                UserName = user.UserName,
                Action = log.Action,
                EntityName = log.EntityName,
                EntityId = log.EntityId,
                OldValues = log.OldValues,
                NewValues = log.NewValues,
                IpAddress = log.IpAddress,
                CreatedAtUtc = log.CreatedAtUtc,
            };

        // Business-local dates → UTC bounds, so "today" means today in Dubai.
        if (query.From is { } fromDate)
        {
            var fromUtc = clock.ToUtc(fromDate, TimeOnly.MinValue);
            rows = rows.Where(r => r.CreatedAtUtc >= fromUtc);
        }

        if (query.To is { } toDate)
        {
            var toUtc = clock.ToUtc(toDate.AddDays(1), TimeOnly.MinValue);
            rows = rows.Where(r => r.CreatedAtUtc < toUtc);
        }

        if (query.UserId is { } userId)
        {
            rows = rows.Where(r => r.UserId == userId);
        }

        if (!string.IsNullOrWhiteSpace(query.EntityName))
        {
            var entityName = query.EntityName.Trim();
            rows = rows.Where(r => r.EntityName == entityName);
        }

        if (query.Action is { } action)
        {
            rows = rows.Where(r => r.Action == action);
        }

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var term = query.Search.Trim();
            rows = rows.Where(r => r.EntityId.Contains(term) || (r.UserName != null && r.UserName.Contains(term)));
        }

        var page = Math.Max(1, query.Page);
        var pageSize = Math.Clamp(query.PageSize, 1, PagedRequest.MaxPageSize);
        var total = await rows.CountAsync(cancellationToken);
        var items = await rows
            .OrderByDescending(r => r.CreatedAtUtc).ThenByDescending(r => r.Id)
            .Skip((page - 1) * pageSize).Take(pageSize)
            .ToListAsync(cancellationToken);

        return new PagedResult<AuditLogItem>(
            items.Select(r => new AuditLogItem(
                r.Id,
                r.UserId,
                r.UserName,
                r.Action,
                r.EntityName,
                r.EntityId,
                AuditChanges.Parse(r.OldValues, r.NewValues),
                r.IpAddress,
                r.CreatedAtUtc)).ToList(),
            page,
            pageSize,
            total);
    }

    private sealed class AuditRow
    {
        public long Id { get; init; }

        public Guid? UserId { get; init; }

        public string? UserName { get; init; }

        public AuditAction Action { get; init; }

        public string EntityName { get; init; } = string.Empty;

        public string EntityId { get; init; } = string.Empty;

        public string? OldValues { get; init; }

        public string? NewValues { get; init; }

        public string? IpAddress { get; init; }

        public DateTime CreatedAtUtc { get; init; }
    }
}
