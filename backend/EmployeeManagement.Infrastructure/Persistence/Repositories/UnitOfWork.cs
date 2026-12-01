using EmployeeManagement.Application.Abstractions;
using EmployeeManagement.Application.Common;
using EmployeeManagement.Infrastructure.Persistence.Interceptors;
using Microsoft.EntityFrameworkCore;

namespace EmployeeManagement.Infrastructure.Persistence.Repositories;

/// <summary>
/// Saves through the shared <see cref="AppDbContext"/>. Transactions run inside the execution strategy, which is required
/// because <c>EnableRetryOnFailure</c> forbids user-initiated transactions outside it (PLAN §4.3).
/// </summary>
/// <remarks>
/// <para>
/// Retry safety: the strategy re-runs the whole delegate on the same context after a transient failure. Microsoft's
/// pattern for that (<c>SaveChanges(acceptAllChangesOnSuccess: false)</c>, then <c>AcceptAllChanges()</c> after commit) only
/// works with a single save per transaction; ours contain several, and <c>UserManager</c> calls <c>SaveChanges</c> itself
/// (accepting everything tracked). So the context is snapshotted before the transaction instead, and every failed or
/// rolled-back attempt restores it (<see cref="ChangeTrackerSnapshot"/>). The retry then starts from the same state as the
/// first attempt: an update is applied again rather than silently skipped, rows added by the failed attempt are not
/// inserted twice, and audit rows are written once.
/// </para>
/// <para>
/// Remaining limits: (1) work outside the database is not undone (a cache invalidation is idempotent; files written inside a
/// transaction may be orphaned); (2) if the connection drops during <c>COMMIT</c> after the server committed, the retry runs
/// against already-changed rows — RowVersion-checked updates then fail with a concurrency conflict rather than applying
/// twice, but an insert-only operation could repeat. EF Core's <c>verifySucceeded</c> hook would be needed per operation to
/// close that window; it is not used here.
/// </para>
/// </remarks>
internal sealed class UnitOfWork(AppDbContext dbContext, AuditScope auditScope) : IUnitOfWork
{
    /// <summary>Saves; a RowVersion conflict surfaces as <see cref="ConcurrencyConflictException"/> (no EF types upstream).</summary>
    public async Task<int> SaveChangesAsync(CancellationToken cancellationToken)
    {
        try
        {
            return await dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException exception)
        {
            throw new ConcurrencyConflictException("The record was changed by another request.", exception);
        }
    }

    public Task ExecuteInTransactionAsync(Func<CancellationToken, Task> work, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(work);
        return ExecuteInTransactionAsync(
            async token =>
            {
                await work(token);
                return true;
            },
            cancellationToken);
    }

    public Task<T> ExecuteInTransactionAsync<T>(Func<CancellationToken, Task<T>> work, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(work);
        return RunAsync(work, shouldCommit: _ => true, cancellationToken);
    }

    public Task<Result<T>> ExecuteResultInTransactionAsync<T>(
        Func<CancellationToken, Task<Result<T>>> work,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(work);
        return RunAsync(work, shouldCommit: result => result.IsSuccess, cancellationToken);
    }

    private Task<T> RunAsync<T>(Func<CancellationToken, Task<T>> work, Func<T, bool> shouldCommit, CancellationToken cancellationToken)
    {
        // Already inside a transaction (nested call): join it; the outer call owns commit, rollback and retries.
        if (dbContext.Database.CurrentTransaction is not null)
        {
            return work(cancellationToken);
        }

        var snapshot = ChangeTrackerSnapshot.Capture(dbContext, auditScope);
        var strategy = dbContext.Database.CreateExecutionStrategy();
        return strategy.ExecuteAsync(
            async token =>
            {
                await using var transaction = await dbContext.Database.BeginTransactionAsync(token);
                T result;
                try
                {
                    result = await work(token);
                    if (shouldCommit(result))
                    {
                        await transaction.CommitAsync(token);
                        return result;
                    }

                    await transaction.RollbackAsync(token);
                }
                catch
                {
                    // The transaction is rolled back (on dispose); forget what this attempt did before a retry or the caller sees it.
                    snapshot.Restore();
                    throw;
                }

                snapshot.Restore();
                return result;
            },
            cancellationToken);
    }
}
