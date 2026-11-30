namespace EmployeeManagement.Application.Common;

/// <summary>
/// Raised by the persistence layer when a unique index or key rejects a write (SQL Server errors 2601/2627).
/// Carries only the constraint name: the database message contains the duplicate value (e.g. a National ID), so it is
/// deliberately not kept, to keep it out of logs.
/// </summary>
public sealed class UniqueConstraintViolationException : Exception
{
    public UniqueConstraintViolationException()
        : this("unknown")
    {
    }

    public UniqueConstraintViolationException(string constraintName)
        : base($"Unique constraint '{constraintName}' was violated.")
    {
        ConstraintName = constraintName;
    }

    public UniqueConstraintViolationException(string constraintName, Exception innerException)
        : base($"Unique constraint '{constraintName}' was violated.", innerException)
    {
        ConstraintName = constraintName;
    }

    public string ConstraintName { get; } = "unknown";
}
