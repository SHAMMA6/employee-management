using EmployeeManagement.Application.Common;

namespace EmployeeManagement.Application.Signatures;

/// <summary>Signature status after an upload.</summary>
/// <param name="HasSignature">Whether a signature is on file.</param>
/// <param name="UpdatedAtUtc">When the profile (and its signature) last changed (UTC).</param>
public sealed record SignatureInfo(bool HasSignature, DateTime? UpdatedAtUtc);

/// <summary>An uploaded file as the service sees it (no ASP.NET types).</summary>
public sealed record SignatureUpload(Stream Content, long Length, string FileName, string ContentType);

/// <summary>Signature errors with their exact messages (PLAN §6.4).</summary>
public static class SignatureErrors
{
    public const string InvalidFileCode = "signature.invalid_file";
    public const string InvalidFileMessage = "Signature must be a PNG or JPEG image.";

    public static readonly Error InvalidFile = Error.Validation(
        InvalidFileCode,
        InvalidFileMessage,
        new Dictionary<string, string[]> { ["file"] = [InvalidFileMessage] });

    public static readonly Error AlreadyExists =
        Error.Conflict("signature.already_exists", "A signature is already on file. Contact the administrator to change it.");

    public static readonly Error NotFound = Error.NotFound("signature.not_found", "No signature is on file.");

    public static Error TooLarge(long maxBytes) =>
        Error.PayloadTooLarge("signature.too_large", $"Signature must be {FormatSize(maxBytes)} or smaller.");

    public static Error DimensionsTooLarge(int maxWidth, int maxHeight)
    {
        var message = $"Signature must be at most {maxWidth} × {maxHeight} pixels.";
        return Error.Validation(InvalidFileCode, message, new Dictionary<string, string[]> { ["file"] = [message] });
    }

    private static string FormatSize(long bytes) =>
        bytes % 1_048_576 == 0 ? $"{bytes / 1_048_576} MB" : $"{bytes / 1024} KB";
}
