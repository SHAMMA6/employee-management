namespace EmployeeManagement.Application.Common;

/// <summary>
/// Raised by the persistence layer when an optimistic-concurrency check (RowVersion) fails, so services can return 409
/// without depending on EF Core.
/// </summary>
public sealed class ConcurrencyConflictException : Exception
{
    public ConcurrencyConflictException()
        : base("The record was changed by another request.")
    {
    }

    public ConcurrencyConflictException(string message)
        : base(message)
    {
    }

    public ConcurrencyConflictException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
