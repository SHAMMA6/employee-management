namespace EmployeeManagement.Infrastructure.Identity;

/// <summary>Claim names in the access token. Inbound claim mapping is off, so these names are used as-is.</summary>
public static class AuthClaims
{
    public const string Subject = "sub";
    public const string Name = "name";
    public const string Email = "email";
    public const string Role = "role";
    public const string JwtId = "jti";
    public const string EmployeeId = "employee_id";

    /// <summary>Present (value <c>true</c>) only while a temporary password must be changed.</summary>
    public const string MustChangePassword = "must_change_password";
}
