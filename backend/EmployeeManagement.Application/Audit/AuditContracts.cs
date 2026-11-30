using System.Text.Json;
using EmployeeManagement.Application.Common;
using EmployeeManagement.Domain.Auditing;

namespace EmployeeManagement.Application.Audit;

/// <summary>One changed field (National IDs are already masked when written).</summary>
/// <param name="Field">Field name.</param>
/// <param name="OldValue">Value before, if any.</param>
/// <param name="NewValue">Value after, if any.</param>
public sealed record AuditChange(string Field, string? OldValue, string? NewValue);

/// <summary>One audit entry with field-level changes.</summary>
/// <param name="Id">Entry ID.</param>
/// <param name="UserId">Who did it (null for the system).</param>
/// <param name="UserName">Their user name, if the account still exists.</param>
/// <param name="Action">What was done.</param>
/// <param name="EntityName">e.g. <c>Employee</c>.</param>
/// <param name="EntityId">Affected record.</param>
/// <param name="Changes">Old → new per field.</param>
/// <param name="IpAddress">Client IP.</param>
/// <param name="CreatedAtUtc">When (UTC).</param>
public sealed record AuditLogItem(
    long Id,
    Guid? UserId,
    string? UserName,
    AuditAction Action,
    string EntityName,
    string EntityId,
    IReadOnlyList<AuditChange> Changes,
    string? IpAddress,
    DateTime CreatedAtUtc);

/// <summary>Audit log filters.</summary>
/// <param name="From">First business date (inclusive).</param>
/// <param name="To">Last business date (inclusive).</param>
/// <param name="UserId">Who did it.</param>
/// <param name="EntityName">e.g. <c>Employee</c> or <c>AttendanceRecord</c>.</param>
/// <param name="Action">e.g. <c>Deleted</c>.</param>
/// <param name="Search">Entity ID or user name.</param>
/// <param name="Page">1-based page.</param>
/// <param name="PageSize">1–100.</param>
public sealed record AuditLogQuery(
    DateOnly? From = null,
    DateOnly? To = null,
    Guid? UserId = null,
    string? EntityName = null,
    AuditAction? Action = null,
    string? Search = null,
    int Page = 1,
    int PageSize = PagedRequest.DefaultPageSize);

/// <summary>Turns the stored old/new JSON into a field list for the diff viewer.</summary>
public static class AuditChanges
{
    public static IReadOnlyList<AuditChange> Parse(string? oldValuesJson, string? newValuesJson)
    {
        var oldValues = Read(oldValuesJson);
        var newValues = Read(newValuesJson);
        return oldValues.Keys.Union(newValues.Keys, StringComparer.Ordinal)
            .Select(field => new AuditChange(
                field,
                oldValues.GetValueOrDefault(field),
                newValues.GetValueOrDefault(field)))
            .ToList();
    }

    private static Dictionary<string, string?> Read(string? json)
    {
        var values = new Dictionary<string, string?>(StringComparer.Ordinal);
        if (string.IsNullOrWhiteSpace(json))
        {
            return values;
        }

        using var document = JsonDocument.Parse(json);
        if (document.RootElement.ValueKind != JsonValueKind.Object)
        {
            return values;
        }

        foreach (var property in document.RootElement.EnumerateObject())
        {
            values[property.Name] = property.Value.ValueKind switch
            {
                JsonValueKind.Null or JsonValueKind.Undefined => null,
                JsonValueKind.String => property.Value.GetString(),
                _ => property.Value.GetRawText(),
            };
        }

        return values;
    }
}
