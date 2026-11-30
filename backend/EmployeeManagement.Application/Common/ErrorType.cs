namespace EmployeeManagement.Application.Common;

/// <summary>Category of an expected failure. The API maps each one to an HTTP status (PLAN §6.6).</summary>
public enum ErrorType
{
    /// <summary>400: request validation failed.</summary>
    Validation,

    /// <summary>401: not authenticated, invalid credentials or locked out.</summary>
    Unauthorized,

    /// <summary>403: wrong role, inactive account or password change required.</summary>
    Forbidden,

    /// <summary>404: not found (includes soft-deleted employees).</summary>
    NotFound,

    /// <summary>409: uniqueness, duplicate, concurrency or state conflict.</summary>
    Conflict,

    /// <summary>413: uploaded file too large.</summary>
    PayloadTooLarge,

    /// <summary>422: business-rule violation, e.g. outside the check-in window.</summary>
    BusinessRule,
}
