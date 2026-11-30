using EmployeeManagement.Application.Abstractions;
using EmployeeManagement.Application.Common;
using Microsoft.EntityFrameworkCore;

namespace EmployeeManagement.Infrastructure.Persistence.Repositories;

/// <summary>
/// Saves through the shared <see cref="AppDbContext"/>. Transactions run inside the execution strategy, which is required
/// because <c>EnableRetryOnFailure</c> forbids user-initiated transactions outside it (PLAN §4.3).
/// </summary>
internal sealed class UnitOfWork(AppDbContext dbContext) : IUnitOfWork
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

        // Already inside a transaction (nested call): join it.
        if (dbContext.Database.CurrentTransaction is not null)
        {
            return work(cancellationToken);
        }

        var strategy = dbContext.Database.CreateExecutionStrategy();
        return strategy.ExecuteAsync(
            async token =>
            {
                await using var transaction = await dbContext.Database.BeginTransactionAsync(token);
                var result = await work(token);
                await transaction.CommitAsync(token);
                return result;
            },
            cancellationToken);
    }

    public Task<Result<T>> ExecuteResultInTransactionAsync<T>(
        Func<CancellationToken, Task<Result<T>>> work,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(work);

        if (dbContext.Database.CurrentTransaction is not null)
        {
            return work(cancellationToken);
        }

        var strategy = dbContext.Database.CreateExecutionStrategy();
        return strategy.ExecuteAsync(
            async token =>
            {
                await using var transaction = await dbContext.Database.BeginTransactionAsync(token);
                var result = await work(token);
                if (result.IsSuccess)
                {
                    await transaction.CommitAsync(token);
                }
                else
                {
                    await transaction.RollbackAsync(token);
                }

                return result;
            },
            cancellationToken);
    }
}
