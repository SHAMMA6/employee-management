using EmployeeManagement.Api.Infrastructure;
using EmployeeManagement.Application.Abstractions;
using EmployeeManagement.Application.Audit;
using EmployeeManagement.Application.Common;
using EmployeeManagement.Application.Dashboard;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EmployeeManagement.Api.Controllers;

/// <summary>Admin dashboard (PLAN §7.5).</summary>
[Route("api/dashboard")]
[Authorize(Policy = AuthorizationPolicies.AdminOnly)]
public sealed class DashboardController(IDashboardQueries dashboard) : ApiControllerBase
{
    /// <summary>Today's and this week's numbers plus a 6-week trend (active employees only).</summary>
    [HttpGet("summary")]
    [ProducesResponseType<DashboardSummary>(StatusCodes.Status200OK)]
    public async Task<ActionResult<DashboardSummary>> Summary(CancellationToken cancellationToken) =>
        Ok(await dashboard.GetSummaryAsync(cancellationToken));
}

/// <summary>Audit trail of sensitive actions (spec §9). National IDs are masked.</summary>
[Route("api/audit-logs")]
[Authorize(Policy = AuthorizationPolicies.AdminOnly)]
public sealed class AuditLogsController(IAuditLogQueries auditLogs) : ApiControllerBase
{
    /// <summary>Newest first, with field-level old → new values.</summary>
    [HttpGet]
    [ProducesResponseType<PagedResult<AuditLogItem>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<PagedResult<AuditLogItem>>> List([FromQuery] AuditLogQuery query, CancellationToken cancellationToken) =>
        Ok(await auditLogs.ListAsync(query, cancellationToken));
}
