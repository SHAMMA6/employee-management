namespace EmployeeManagement.Application.Common;

/// <summary>
/// An expected failure with a stable machine-readable <see cref="Code"/> (PLAN §6.4) and the exact user-facing message.
/// </summary>
public sealed record Error(string Code, string Message, ErrorType Type)
{
    /// <summary>Field-level messages keyed by camelCase field name, so the UI can map them onto form controls.</summary>
    public IReadOnlyDictionary<string, string[]>? FieldErrors { get; init; }

    public static Error Validation(string code, string message, IReadOnlyDictionary<string, string[]>? fieldErrors = null) =>
        new(code, message, ErrorType.Validation) { FieldErrors = fieldErrors };

    public static Error Unauthorized(string code, string message) => new(code, message, ErrorType.Unauthorized);

    public static Error Forbidden(string code, string message) => new(code, message, ErrorType.Forbidden);

    public static Error NotFound(string code, string message) => new(code, message, ErrorType.NotFound);

    public static Error Conflict(string code, string message, string? field = null) =>
        new(code, message, ErrorType.Conflict)
        {
            FieldErrors = field is null ? null : new Dictionary<string, string[]> { [field] = [message] },
        };

    public static Error PayloadTooLarge(string code, string message) => new(code, message, ErrorType.PayloadTooLarge);

    public static Error BusinessRule(string code, string message) => new(code, message, ErrorType.BusinessRule);
}
