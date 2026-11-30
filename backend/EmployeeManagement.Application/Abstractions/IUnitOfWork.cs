namespace EmployeeManagement.Application.Abstractions;

/// <summary>Commits tracked changes made through the repositories.</summary>
public interface IUnitOfWork
{
    Task<int> SaveChangesAsync(CancellationToken cancellationToken);

    /// <summary>
    /// Runs multi-step work (several saves) in one database transaction inside the retrying execution strategy.
    /// The work may run again on a transient failure, so it must be safe to retry.
    /// </summary>
    Task ExecuteInTransactionAsync(Func<CancellationToken, Task> work, CancellationToken cancellationToken);

    /// <inheritdoc cref="ExecuteInTransactionAsync(Func{CancellationToken, Task}, CancellationToken)"/>
    Task<T> ExecuteInTransactionAsync<T>(Func<CancellationToken, Task<T>> work, CancellationToken cancellationToken);

    /// <summary>
    /// Like <see cref="ExecuteInTransactionAsync{T}"/>, but rolls the transaction back when the work returns a failed
    /// <see cref="Common.Result{T}"/>, e.g. when the user account cannot be created after the employee row was saved.
    /// </summary>
    Task<Common.Result<T>> ExecuteResultInTransactionAsync<T>(
        Func<CancellationToken, Task<Common.Result<T>>> work,
        CancellationToken cancellationToken);
}
