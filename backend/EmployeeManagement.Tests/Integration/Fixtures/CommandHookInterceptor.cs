using System.Data.Common;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace EmployeeManagement.Tests.Integration.Fixtures;

/// <summary>
/// Runs a test hook right before every SQL command whose text matches, e.g. to inject a transient fault or to hold two
/// requests at the same point. The hook receives the 1-based number of the matching command.
/// </summary>
public sealed class CommandHookInterceptor(Func<string, bool> matches, Func<int, CancellationToken, Task> beforeExecute)
    : DbCommandInterceptor
{
    private int _matchCount;

    /// <summary>How many commands matched so far.</summary>
    public int MatchCount => Volatile.Read(ref _matchCount);

    /// <summary>A hook that throws <see cref="TimeoutException"/> (transient for SQL Server's retrying strategy) on the given match only.</summary>
    public static CommandHookInterceptor FailOnce(Func<string, bool> matches, int onMatch = 1) =>
        new(matches, (number, _) => number == onMatch
            ? Task.FromException(new TimeoutException("Injected transient fault."))
            : Task.CompletedTask);

    public override async ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
        DbCommand command,
        CommandEventData eventData,
        InterceptionResult<DbDataReader> result,
        CancellationToken cancellationToken = default)
    {
        await HookAsync(command, cancellationToken);
        return result;
    }

    public override async ValueTask<InterceptionResult<int>> NonQueryExecutingAsync(
        DbCommand command,
        CommandEventData eventData,
        InterceptionResult<int> result,
        CancellationToken cancellationToken = default)
    {
        await HookAsync(command, cancellationToken);
        return result;
    }

    public override async ValueTask<InterceptionResult<object>> ScalarExecutingAsync(
        DbCommand command,
        CommandEventData eventData,
        InterceptionResult<object> result,
        CancellationToken cancellationToken = default)
    {
        await HookAsync(command, cancellationToken);
        return result;
    }

    private Task HookAsync(DbCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        return matches(command.CommandText)
            ? beforeExecute(Interlocked.Increment(ref _matchCount), cancellationToken)
            : Task.CompletedTask;
    }
}
