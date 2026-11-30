using EmployeeManagement.Domain.Common;
using EmployeeManagement.Domain.Shared;

namespace EmployeeManagement.Domain.Employees;

/// <summary>
/// An employee profile. Identity data (email, role, login) lives on the linked user account; this entity holds the HR record.
/// </summary>
public sealed class Employee : EntityBase, IAuditedEntity, ISoftDeletable
{
    public const int EmployeeNumberMaxLength = 20;
    public const int NameMinLength = 2;
    public const int NameMaxLength = 50;
    public const int PhoneNumberMaxLength = 20;
    public const int NationalIdMaxLength = 20;
    public const int SignaturePathMaxLength = 260;

    private Employee()
    {
    }

    /// <summary><c>EMP-00012</c>. Assigned by a database sequence on insert and immutable afterwards (PLAN D-09).</summary>
    public string EmployeeNumber { get; private set; } = string.Empty;

    public string FirstName { get; private set; } = string.Empty;

    public string LastName { get; private set; } = string.Empty;

    /// <summary>E.164 format, e.g. <c>+971501234567</c> (PLAN D-14). Normalized by the application layer.</summary>
    public string PhoneNumber { get; private set; } = string.Empty;

    /// <summary>Normalized National ID (PLAN D-13). Never log or display it unmasked.</summary>
    public string NationalId { get; private set; } = string.Empty;

    public DateOnly DateOfBirth { get; private set; }

    /// <summary>Relative storage key of the signature image (never a full path), or <see langword="null"/>.</summary>
    public string? SignaturePath { get; private set; }

    public bool IsActive { get; private set; }

    public DateTime CreatedAtUtc { get; private set; }

    public Guid CreatedByUserId { get; private set; }

    public DateTime? UpdatedAtUtc { get; private set; }

    public Guid? UpdatedByUserId { get; private set; }

    public bool IsDeleted { get; private set; }

    public DateTime? DeletedAtUtc { get; private set; }

    public Guid? DeletedByUserId { get; private set; }

    public byte[] RowVersion { get; private set; } = [];

    public string FullName => $"{FirstName} {LastName}";

    public bool HasSignature => SignaturePath is not null;

    public static Employee Create(
        string firstName,
        string lastName,
        string phoneNumber,
        string nationalId,
        DateOnly dateOfBirth,
        bool isActive = true)
    {
        var employee = new Employee { IsActive = isActive };
        employee.SetDetails(firstName, lastName, phoneNumber, nationalId, dateOfBirth);
        return employee;
    }

    public void UpdateDetails(string firstName, string lastName, string phoneNumber, string nationalId, DateOnly dateOfBirth)
    {
        EnsureNotDeleted();
        SetDetails(firstName, lastName, phoneNumber, nationalId, dateOfBirth);
    }

    public void Activate()
    {
        EnsureNotDeleted();
        IsActive = true;
    }

    public void Deactivate()
    {
        EnsureNotDeleted();
        IsActive = false;
    }

    /// <summary>Hides the employee everywhere and blocks login. Attendance and audit history are kept (PLAN D-07).</summary>
    public void SoftDelete(Guid deletedByUserId, DateTime deletedAtUtc)
    {
        EnsureNotDeleted();
        IsDeleted = true;
        IsActive = false;
        DeletedAtUtc = Guard.Utc(deletedAtUtc, nameof(deletedAtUtc));
        DeletedByUserId = deletedByUserId;
    }

    /// <summary>Points the profile at a new signature image. Returns the previous storage key so it can be removed after commit.</summary>
    public string? SetSignature(string storageKey)
    {
        EnsureNotDeleted();
        var previous = SignaturePath;
        SignaturePath = Guard.RequiredText(storageKey, "Signature storage key", SignaturePathMaxLength);
        return previous;
    }

    /// <summary>Clears the signature. Returns the removed storage key, or <see langword="null"/> when there was none.</summary>
    public string? RemoveSignature()
    {
        EnsureNotDeleted();
        var previous = SignaturePath;
        SignaturePath = null;
        return previous;
    }

    private void SetDetails(string firstName, string lastName, string phoneNumber, string nationalId, DateOnly dateOfBirth)
    {
        FirstName = Guard.RequiredText(firstName, "First name", NameMaxLength, NameMinLength);
        LastName = Guard.RequiredText(lastName, "Last name", NameMaxLength, NameMinLength);
        PhoneNumber = Guard.RequiredText(phoneNumber, "Phone number", PhoneNumberMaxLength);
        NationalId = Guard.RequiredText(NationalIdMasker.Normalize(nationalId ?? string.Empty), "National ID", NationalIdMaxLength);
        DateOfBirth = dateOfBirth != default ? dateOfBirth : throw new DomainException("Date of birth is required.");
    }

    private void EnsureNotDeleted()
    {
        if (IsDeleted)
        {
            throw new DomainException("A deleted employee cannot be changed.");
        }
    }
}
