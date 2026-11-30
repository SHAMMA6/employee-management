using EmployeeManagement.Domain.Employees;

namespace EmployeeManagement.Application.Employees;

/// <summary>A row in the admin employee list. The National ID is always masked here.</summary>
/// <param name="Id">Employee ID.</param>
/// <param name="EmployeeNumber">e.g. <c>EMP-00012</c>; also the user name.</param>
/// <param name="FirstName">First name.</param>
/// <param name="LastName">Last name.</param>
/// <param name="FullName">First and last name.</param>
/// <param name="Email">Account email.</param>
/// <param name="PhoneNumber">E.164, e.g. <c>+971501234567</c>.</param>
/// <param name="MaskedNationalId">e.g. <c>••••••••5671</c>.</param>
/// <param name="Age">Computed from the date of birth on the business date.</param>
/// <param name="Role"><c>Admin</c> or <c>Employee</c>.</param>
/// <param name="IsActive">Inactive employees cannot sign in or check in.</param>
/// <param name="HasSignature">Whether a signature is on file.</param>
/// <param name="CreatedAtUtc">When the employee was created (UTC).</param>
public sealed record EmployeeListItem(
    Guid Id,
    string EmployeeNumber,
    string FirstName,
    string LastName,
    string FullName,
    string Email,
    string PhoneNumber,
    string MaskedNationalId,
    int Age,
    EmployeeRole Role,
    bool IsActive,
    bool HasSignature,
    DateTime CreatedAtUtc);

/// <summary>Full employee record for the admin details and edit screens.</summary>
/// <param name="Id">Employee ID.</param>
/// <param name="EmployeeNumber">e.g. <c>EMP-00012</c>.</param>
/// <param name="FirstName">First name.</param>
/// <param name="LastName">Last name.</param>
/// <param name="FullName">First and last name.</param>
/// <param name="Email">Account email.</param>
/// <param name="PhoneNumber">E.164.</param>
/// <param name="MaskedNationalId">Masked National ID for display.</param>
/// <param name="Age">Computed age.</param>
/// <param name="Role"><c>Admin</c> or <c>Employee</c>.</param>
/// <param name="IsActive">Account and profile status.</param>
/// <param name="HasSignature">Whether a signature is on file.</param>
/// <param name="CreatedAtUtc">Creation time (UTC).</param>
/// <param name="UserName">Sign-in name (the employee number, or <c>admin</c>).</param>
/// <param name="NationalId">Full normalized National ID; only for the admin edit form (PLAN D-13).</param>
/// <param name="DateOfBirth">Date of birth (<c>yyyy-MM-dd</c>).</param>
/// <param name="UpdatedAtUtc">Last update (UTC).</param>
/// <param name="RowVersion">Concurrency token; send it back unchanged with PUT.</param>
public sealed record EmployeeDetails(
    Guid Id,
    string EmployeeNumber,
    string FirstName,
    string LastName,
    string FullName,
    string Email,
    string PhoneNumber,
    string MaskedNationalId,
    int Age,
    EmployeeRole Role,
    bool IsActive,
    bool HasSignature,
    DateTime CreatedAtUtc,
    string UserName,
    string NationalId,
    DateOnly DateOfBirth,
    DateTime? UpdatedAtUtc,
    string RowVersion);

/// <summary>Creates an employee and its user account (PLAN D-08).</summary>
/// <param name="FirstName">2–50 letters (Arabic included), spaces, apostrophes, hyphens, dots.</param>
/// <param name="LastName">Same rules as the first name.</param>
/// <param name="Email">Unique account email.</param>
/// <param name="PhoneNumber">Any common format; stored as E.164 (default region AE).</param>
/// <param name="NationalId">Spaces and hyphens are ignored; must be unique.</param>
/// <param name="DateOfBirth">Age must be 18–100.</param>
/// <param name="Role"><c>Admin</c> or <c>Employee</c>.</param>
/// <param name="IsActive">Defaults to true.</param>
public sealed record CreateEmployeeRequest(
    string FirstName,
    string LastName,
    string Email,
    string PhoneNumber,
    string NationalId,
    DateOnly DateOfBirth,
    EmployeeRole Role,
    bool IsActive = true);

/// <summary>Updates an employee. Status changes use PATCH /status.</summary>
/// <param name="FirstName">First name.</param>
/// <param name="LastName">Last name.</param>
/// <param name="Email">Account email.</param>
/// <param name="PhoneNumber">Phone number.</param>
/// <param name="NationalId">National ID.</param>
/// <param name="DateOfBirth">Date of birth.</param>
/// <param name="Role">Role; demoting the last active admin is refused.</param>
/// <param name="RowVersion">The value from the details response; a stale value returns 409.</param>
public sealed record UpdateEmployeeRequest(
    string FirstName,
    string LastName,
    string Email,
    string PhoneNumber,
    string NationalId,
    DateOnly DateOfBirth,
    EmployeeRole Role,
    string RowVersion);

/// <summary>Activates or deactivates an employee and its account.</summary>
/// <param name="IsActive">The new status.</param>
public sealed record SetEmployeeStatusRequest(bool IsActive);

/// <summary>The created employee and a temporary password, shown once and never stored in plain text.</summary>
/// <param name="Employee">The new employee.</param>
/// <param name="TemporaryPassword">Must be changed at first sign-in.</param>
public sealed record CreateEmployeeResponse(EmployeeDetails Employee, string TemporaryPassword);

/// <summary>A new temporary password after an admin reset (also unlocks the account and signs it out everywhere).</summary>
/// <param name="TemporaryPassword">Must be changed at the next sign-in.</param>
public sealed record ResetPasswordResponse(string TemporaryPassword);

public enum EmployeeStatusFilter
{
    Active,
    Inactive,
}

/// <summary>Employee list query: paging, whitelisted sort, search and filters (PLAN §6.1).</summary>
/// <param name="Page">1-based page (default 1).</param>
/// <param name="PageSize">1–100 (default 10).</param>
/// <param name="SortBy">One of: employeeNumber, firstName, lastName, email, phoneNumber, dateOfBirth, createdAtUtc, isActive.</param>
/// <param name="SortDirection"><c>asc</c> or <c>desc</c>.</param>
/// <param name="Search">Matches name, employee number, email or phone; an exact National ID also matches.</param>
/// <param name="Status"><c>active</c> or <c>inactive</c>.</param>
/// <param name="Role"><c>Admin</c> or <c>Employee</c>.</param>
public sealed record EmployeeListQuery(
    int Page = 1,
    int PageSize = Common.PagedRequest.DefaultPageSize,
    string? SortBy = null,
    Common.SortDirection SortDirection = Common.SortDirection.Asc,
    string? Search = null,
    EmployeeStatusFilter? Status = null,
    EmployeeRole? Role = null);

/// <summary>The signed-in employee's own profile (read-only, PLAN D-11).</summary>
/// <param name="EmployeeId">Employee ID.</param>
/// <param name="EmployeeNumber">Employee number.</param>
/// <param name="FirstName">First name.</param>
/// <param name="LastName">Last name.</param>
/// <param name="FullName">Full name.</param>
/// <param name="Email">Email.</param>
/// <param name="PhoneNumber">Phone (E.164).</param>
/// <param name="MaskedNationalId">Masked National ID.</param>
/// <param name="DateOfBirth">Date of birth.</param>
/// <param name="Age">Computed age.</param>
/// <param name="HasSignature">Whether a signature is on file.</param>
/// <param name="CanUploadSignature">True only while no signature exists (PLAN D-10).</param>
public sealed record MyProfile(
    Guid EmployeeId,
    string EmployeeNumber,
    string FirstName,
    string LastName,
    string FullName,
    string Email,
    string PhoneNumber,
    string MaskedNationalId,
    DateOnly DateOfBirth,
    int Age,
    bool HasSignature,
    bool CanUploadSignature);
