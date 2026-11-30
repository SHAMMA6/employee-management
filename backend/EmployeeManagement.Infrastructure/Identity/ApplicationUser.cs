using Microsoft.AspNetCore.Identity;

namespace EmployeeManagement.Infrastructure.Identity;

/// <summary>
/// Login account (table <c>Users</c>). <c>UserName</c> is the employee number (or <c>admin</c>); login accepts the user
/// name or the email (PLAN D-08).
/// </summary>
public sealed class ApplicationUser : IdentityUser<Guid>
{
    /// <summary>Linked employee profile. Nullable: an admin may exist without a profile (PLAN D-12).</summary>
    public Guid? EmployeeId { get; set; }

    public bool IsActive { get; set; } = true;

    public DateTime CreatedAtUtc { get; set; }

    public DateTime? LastLoginAtUtc { get; set; }

    /// <summary>Set when an admin issues a temporary password; only the auth endpoints work until it is changed.</summary>
    public bool MustChangePassword { get; set; }
}
