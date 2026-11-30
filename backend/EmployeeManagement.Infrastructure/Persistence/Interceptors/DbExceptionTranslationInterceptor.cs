using System.Text.RegularExpressions;
using EmployeeManagement.Application.Common;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace EmployeeManagement.Infrastructure.Persistence.Interceptors;

/// <summary>
/// Turns SQL Server unique-key violations (errors 2601 and 2627) into <see cref="UniqueConstraintViolationException"/>
/// carrying only the index name, so services can map them to 409 without depending on EF Core or SqlClient.
/// (RowVersion conflicts never reach SaveChangesFailed; <c>UnitOfWork</c> translates those.)
/// </summary>
internal sealed partial class DbExceptionTranslationInterceptor : SaveChangesInterceptor
{
    private const int DuplicateKeyRow = 2601;
    private const int UniqueConstraintViolation = 2627;

    public override void SaveChangesFailed(DbContextErrorEventData eventData)
    {
        ArgumentNullException.ThrowIfNull(eventData);
        Translate(eventData.Exception);
        base.SaveChangesFailed(eventData);
    }

    public override Task SaveChangesFailedAsync(DbContextErrorEventData eventData, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(eventData);
        Translate(eventData.Exception);
        return base.SaveChangesFailedAsync(eventData, cancellationToken);
    }

    internal static void Translate(Exception exception)
    {
        if (FindSqlException(exception) is { Number: DuplicateKeyRow or UniqueConstraintViolation } sqlException)
        {
            // The SQL message contains the duplicate value (e.g. a National ID): keep only the constraint name.
            throw new UniqueConstraintViolationException(ParseConstraintName(sqlException.Message));
        }
    }

    internal static string ParseConstraintName(string message)
    {
        var match = ConstraintNamePattern().Match(message);
        return match.Success ? match.Groups["name"].Value : "unknown";
    }

    private static SqlException? FindSqlException(Exception? exception)
    {
        for (var current = exception; current is not null; current = current.InnerException)
        {
            if (current is SqlException sqlException)
            {
                return sqlException;
            }
        }

        return null;
    }

    [GeneratedRegex(@"(?:unique index|constraint) '(?<name>[^']+)'", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 1000)]
    private static partial Regex ConstraintNamePattern();
}
