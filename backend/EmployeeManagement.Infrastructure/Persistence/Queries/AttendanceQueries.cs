using System.Linq.Expressions;
using EmployeeManagement.Application.Abstractions;
using EmployeeManagement.Application.Attendance;
using EmployeeManagement.Application.Common;
using EmployeeManagement.Application.Options;
using EmployeeManagement.Domain.Attendance;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace EmployeeManagement.Infrastructure.Persistence.Queries;

/// <summary>
/// No-tracking attendance projections (PLAN §4.2, §7.4–7.5). Records of soft-deleted employees are kept in the database but
/// hidden here, like the employees themselves (D-07). Local display times are formatted in memory with the business clock.
/// </summary>
internal sealed class AttendanceQueries(AppDbContext dbContext, IBusinessClock clock, IOptions<AttendanceOptions> options)
    : IAttendanceQueries
{
    public async Task<TodayAttendance> GetTodayAsync(Guid employeeId, CancellationToken cancellationToken)
    {
        var now = clock.Now();
        var row = await Rows().FirstOrDefaultAsync(r => r.EmployeeId == employeeId && r.AttendanceDate == now.Date, cancellationToken);
        return AttendanceViews.Today(now, options.Value, clock, row is null ? null : ToView(row, now.Date));
    }

    public async Task<PagedResult<AttendanceRecordView>> GetMyAttendanceAsync(Guid employeeId, MyAttendanceQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        var rows = Rows().Where(r => r.EmployeeId == employeeId);
        rows = FilterDates(rows, query.From, query.To);
        var ordered = rows.OrderByDescending(r => r.AttendanceDate).ThenBy(r => r.Id);
        return await PageAsync(ordered, query.Page, query.PageSize, cancellationToken);
    }

    public async Task<WeeklySummary> GetWeeklySummaryAsync(Guid employeeId, DateOnly? anyDateInWeek, CancellationToken cancellationToken)
    {
        var now = clock.Now();
        var settings = options.Value;
        var weekStart = WeekCalculator.StartOfWeek(anyDateInWeek ?? now.Date, settings.WeekStartsOn);
        var weekEnd = weekStart.AddDays(6);

        var rows = await Rows()
            .Where(r => r.EmployeeId == employeeId && r.AttendanceDate >= weekStart && r.AttendanceDate <= weekEnd)
            .ToListAsync(cancellationToken);
        return WeeklySummaryBuilder.Build(weekStart, rows.Select(ToDay).ToList(), now, settings, clock);
    }

    public async Task<PagedResult<DailyAttendanceRow>> GetDailyBoardAsync(DailyAttendanceQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        var now = clock.Now();
        var settings = options.Value;
        var date = query.Date ?? now.Date;

        // Everyone without a record that day shares the same status (Off / NotCheckedIn / Absent), so it can be filtered in SQL.
        var noRecordStatus = DayStatusRules.For(null, date, now.Date, now.Time, settings.WorkingDays, settings.ToCheckInWindow());

        var rows =
            from employee in dbContext.Employees.AsNoTracking()
            where employee.IsActive
            join record in dbContext.AttendanceRecords.AsNoTracking().Where(a => a.AttendanceDate == date)
                on employee.Id equals record.EmployeeId into records
            from record in records.DefaultIfEmpty()
            select new DailyRow
            {
                EmployeeId = employee.Id,
                EmployeeNumber = employee.EmployeeNumber,
                FirstName = employee.FirstName,
                LastName = employee.LastName,
                AttendanceId = (Guid?)record.Id,
                Status = (AttendanceStatus?)record.Status,
                CheckInAtUtc = (DateTime?)record.CheckInAtUtc,
                CheckOutAtUtc = record.CheckOutAtUtc,
                WorkedMinutes = record.WorkedMinutes,
            };

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var term = query.Search.Trim();
            rows = rows.Where(r => r.EmployeeNumber.Contains(term) || (r.FirstName + " " + r.LastName).Contains(term));
        }

        rows = query.Status switch
        {
            null => rows,
            DayStatus.Present => rows.Where(r => r.Status == AttendanceStatus.Present),
            DayStatus.Late => rows.Where(r => r.Status == AttendanceStatus.Late),
            { } status when status == noRecordStatus => rows.Where(r => r.Status == null),
            _ => rows.Where(r => false),
        };

        var (page, pageSize) = Paging(query.Page, query.PageSize);
        var total = await rows.CountAsync(cancellationToken);
        var items = await rows
            .OrderBy(r => r.LastName).ThenBy(r => r.FirstName).ThenBy(r => r.EmployeeId)
            .Skip((page - 1) * pageSize).Take(pageSize)
            .ToListAsync(cancellationToken);

        return new PagedResult<DailyAttendanceRow>(
            items.Select(r => new DailyAttendanceRow(
                r.EmployeeId,
                r.EmployeeNumber,
                $"{r.FirstName} {r.LastName}",
                r.Status is { } status ? DayStatusRules.For(status, date, now.Date, now.Time, settings.WorkingDays, settings.ToCheckInWindow()) : noRecordStatus,
                r.AttendanceId,
                r.CheckInAtUtc is { } checkIn ? AttendanceViews.LocalTime(checkIn, clock) : null,
                r.CheckOutAtUtc is { } checkOut ? AttendanceViews.LocalTime(checkOut, clock) : null,
                r.WorkedMinutes,
                r.AttendanceId is not null && AttendanceViews.IsCheckOutMissing(r.CheckOutAtUtc, date, now.Date))).ToList(),
            page,
            pageSize,
            total);
    }

    public async Task<PagedResult<AttendanceRecordView>> GetHistoryAsync(AttendanceHistoryQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        var ordered = ApplySort(Filter(query), AttendanceSort.Resolve(query.SortBy), query.SortDirection == SortDirection.Desc);
        return await PageAsync(ordered, query.Page, query.PageSize, cancellationToken);
    }

    public async Task<PagedResult<EmployeeWeeklySummary>> GetWeeklySummariesAsync(WeeklySummaryQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        var today = clock.Now().Date;
        var weekStart = WeekCalculator.StartOfWeek(query.WeekStart ?? today, options.Value.WeekStartsOn);
        var weekEnd = weekStart.AddDays(6);

        var employees = dbContext.Employees.AsNoTracking().Where(e => e.IsActive);
        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var term = query.Search.Trim();
            employees = employees.Where(e => e.EmployeeNumber.Contains(term) || (e.FirstName + " " + e.LastName).Contains(term));
        }

        var (page, pageSize) = Paging(query.Page, query.PageSize);
        var total = await employees.CountAsync(cancellationToken);
        var items = await employees
            .OrderBy(e => e.LastName).ThenBy(e => e.FirstName).ThenBy(e => e.Id)
            .Skip((page - 1) * pageSize).Take(pageSize)
            .Select(e => new EmployeeWeeklySummary(
                e.Id,
                e.EmployeeNumber,
                e.FirstName + " " + e.LastName,
                dbContext.AttendanceRecords
                    .Where(a => a.EmployeeId == e.Id && a.AttendanceDate >= weekStart && a.AttendanceDate <= weekEnd)
                    .Sum(a => a.WorkedMinutes) ?? 0,
                dbContext.AttendanceRecords
                    .Count(a => a.EmployeeId == e.Id && a.AttendanceDate >= weekStart && a.AttendanceDate <= weekEnd),
                dbContext.AttendanceRecords
                    .Count(a => a.EmployeeId == e.Id && a.AttendanceDate >= weekStart && a.AttendanceDate <= weekEnd && a.Status == AttendanceStatus.Late),
                dbContext.AttendanceRecords
                    .Count(a => a.EmployeeId == e.Id && a.AttendanceDate >= weekStart && a.AttendanceDate <= weekEnd && a.CheckOutAtUtc == null && a.AttendanceDate < today)))
            .ToListAsync(cancellationToken);

        return new PagedResult<EmployeeWeeklySummary>(items, page, pageSize, total);
    }

    public async Task<IReadOnlyList<AttendanceExportRow>> GetExportRowsAsync(AttendanceExportQuery query, int limit, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        var history = query.ToHistoryQuery();
        var today = clock.Now().Date;
        var rows = await ApplySort(Filter(history), AttendanceSort.Resolve(query.SortBy), query.SortDirection == SortDirection.Desc)
            .Take(limit)
            .ToListAsync(cancellationToken);

        return rows.Select(r => new AttendanceExportRow(
            r.EmployeeNumber,
            $"{r.FirstName} {r.LastName}",
            r.AttendanceDate,
            r.AttendanceDate.DayOfWeek.ToString(),
            AttendanceViews.LocalTime(r.CheckInAtUtc, clock),
            r.CheckOutAtUtc is { } checkOut ? AttendanceViews.LocalTime(checkOut, clock) : string.Empty,
            AttendanceViews.HoursMinutes(r.WorkedMinutes),
            r.WorkedMinutes,
            r.Status,
            AttendanceViews.IsCheckOutMissing(r.CheckOutAtUtc, r.AttendanceDate, today))).ToList();
    }

    public async Task<AttendanceRecordView?> GetByIdAsync(Guid id, CancellationToken cancellationToken)
    {
        var row = await Rows().FirstOrDefaultAsync(r => r.Id == id, cancellationToken);
        return row is null ? null : ToView(row, clock.Now().Date);
    }

    internal static IOrderedQueryable<AttendanceRow> ApplySort(IQueryable<AttendanceRow> rows, string sortKey, bool descending)
    {
        var ordered = sortKey switch
        {
            AttendanceSort.AttendanceDate => ThenBy(By(rows, r => r.AttendanceDate, descending), r => r.CheckInAtUtc, descending),
            AttendanceSort.EmployeeNumber => ThenBy(By(rows, r => r.EmployeeNumber, descending), r => r.AttendanceDate, descending),
            AttendanceSort.EmployeeName => ThenBy(ThenBy(By(rows, r => r.LastName, descending), r => r.FirstName, descending), r => r.AttendanceDate, descending),
            AttendanceSort.CheckInAtUtc => By(rows, r => r.CheckInAtUtc, descending),
            AttendanceSort.WorkedMinutes => By(rows, r => r.WorkedMinutes, descending),
            AttendanceSort.Status => ThenBy(By(rows, r => r.Status, descending), r => r.AttendanceDate, descending),
            _ => throw new ArgumentOutOfRangeException(nameof(sortKey), sortKey, "Unsupported sort key."),
        };

        return ordered.ThenBy(r => r.Id); // stable pages
    }

    private IQueryable<AttendanceRow> Rows() =>
        from record in dbContext.AttendanceRecords.AsNoTracking()
        join employee in dbContext.Employees.AsNoTracking() on record.EmployeeId equals employee.Id
        select new AttendanceRow
        {
            Id = record.Id,
            EmployeeId = record.EmployeeId,
            EmployeeNumber = employee.EmployeeNumber,
            FirstName = employee.FirstName,
            LastName = employee.LastName,
            AttendanceDate = record.AttendanceDate,
            CheckInAtUtc = record.CheckInAtUtc,
            CheckOutAtUtc = record.CheckOutAtUtc,
            WorkedMinutes = record.WorkedMinutes,
            Status = record.Status,
            IsCorrected = record.CorrectedByUserId != null,
            RowVersion = record.RowVersion,
        };

    private IQueryable<AttendanceRow> Filter(AttendanceHistoryQuery query)
    {
        var rows = FilterDates(Rows(), query.From, query.To);
        if (query.EmployeeId is { } employeeId)
        {
            rows = rows.Where(r => r.EmployeeId == employeeId);
        }

        if (query.Status is { } status)
        {
            rows = rows.Where(r => r.Status == status);
        }

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var term = query.Search.Trim();
            rows = rows.Where(r => r.EmployeeNumber.Contains(term) || (r.FirstName + " " + r.LastName).Contains(term));
        }

        return rows;
    }

    private static IQueryable<AttendanceRow> FilterDates(IQueryable<AttendanceRow> rows, DateOnly? from, DateOnly? to)
    {
        if (from is { } start)
        {
            rows = rows.Where(r => r.AttendanceDate >= start);
        }

        if (to is { } end)
        {
            rows = rows.Where(r => r.AttendanceDate <= end);
        }

        return rows;
    }

    private async Task<PagedResult<AttendanceRecordView>> PageAsync(
        IOrderedQueryable<AttendanceRow> rows,
        int requestedPage,
        int requestedPageSize,
        CancellationToken cancellationToken)
    {
        var (page, pageSize) = Paging(requestedPage, requestedPageSize);
        var total = await rows.CountAsync(cancellationToken);
        var items = await rows.Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(cancellationToken);
        var today = clock.Now().Date;
        return new PagedResult<AttendanceRecordView>(items.Select(r => ToView(r, today)).ToList(), page, pageSize, total);
    }

    private AttendanceRecordView ToView(AttendanceRow row, DateOnly today) => AttendanceViews.ToView(ToDay(row), clock, today);

    private static AttendanceDay ToDay(AttendanceRow row) =>
        new(
            row.Id,
            row.EmployeeId,
            row.EmployeeNumber,
            $"{row.FirstName} {row.LastName}",
            row.AttendanceDate,
            row.CheckInAtUtc,
            row.CheckOutAtUtc,
            row.WorkedMinutes,
            row.Status,
            row.IsCorrected,
            row.RowVersion);

    private static (int Page, int PageSize) Paging(int page, int pageSize) =>
        (Math.Max(1, page), Math.Clamp(pageSize, 1, PagedRequest.MaxPageSize));

    private static IOrderedQueryable<AttendanceRow> By<TKey>(IQueryable<AttendanceRow> rows, Expression<Func<AttendanceRow, TKey>> key, bool descending) =>
        descending ? rows.OrderByDescending(key) : rows.OrderBy(key);

    private static IOrderedQueryable<AttendanceRow> ThenBy<TKey>(IOrderedQueryable<AttendanceRow> rows, Expression<Func<AttendanceRow, TKey>> key, bool descending) =>
        descending ? rows.ThenByDescending(key) : rows.ThenBy(key);
}

/// <summary>Flat attendance projection used for filtering, sorting and paging.</summary>
internal sealed class AttendanceRow
{
    public Guid Id { get; init; }

    public Guid EmployeeId { get; init; }

    public string EmployeeNumber { get; init; } = string.Empty;

    public string FirstName { get; init; } = string.Empty;

    public string LastName { get; init; } = string.Empty;

    public DateOnly AttendanceDate { get; init; }

    public DateTime CheckInAtUtc { get; init; }

    public DateTime? CheckOutAtUtc { get; init; }

    public int? WorkedMinutes { get; init; }

    public AttendanceStatus Status { get; init; }

    public bool IsCorrected { get; init; }

    public byte[] RowVersion { get; init; } = [];
}

/// <summary>One active employee with that day's record, if any.</summary>
internal sealed class DailyRow
{
    public Guid EmployeeId { get; init; }

    public string EmployeeNumber { get; init; } = string.Empty;

    public string FirstName { get; init; } = string.Empty;

    public string LastName { get; init; } = string.Empty;

    public Guid? AttendanceId { get; init; }

    public AttendanceStatus? Status { get; init; }

    public DateTime? CheckInAtUtc { get; init; }

    public DateTime? CheckOutAtUtc { get; init; }

    public int? WorkedMinutes { get; init; }
}
