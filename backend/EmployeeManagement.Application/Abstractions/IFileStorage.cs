namespace EmployeeManagement.Application.Abstractions;

/// <summary>
/// Private file storage outside the web root (PLAN D-10, §8 S8). Files get random names; keys are validated on every
/// read and delete, so a key can never point outside the storage folder.
/// </summary>
public interface IFileStorage
{
    /// <summary>Stores PNG bytes under a new random key such as <c>3f2a…9c.png</c>.</summary>
    Task<string> SavePngAsync(byte[] content, CancellationToken cancellationToken);

    /// <summary>The file's bytes, or <see langword="null"/> when the key is unknown or malformed.</summary>
    Task<byte[]?> ReadAsync(string key, CancellationToken cancellationToken);

    /// <summary>Best effort: a missing file or malformed key is ignored.</summary>
    Task DeleteAsync(string key, CancellationToken cancellationToken);
}

public enum ImageRejection
{
    None,
    UnsupportedFormat,
    Corrupt,
    DimensionsTooLarge,
}

/// <summary>Either the re-encoded PNG or the reason the upload was rejected.</summary>
public sealed record ImageProcessingResult(byte[]? Png, ImageRejection Rejection)
{
    public bool IsValid => Rejection == ImageRejection.None && Png is not null;

    public static ImageProcessingResult Valid(byte[] png) => new(png, ImageRejection.None);

    public static ImageProcessingResult Rejected(ImageRejection reason) => new(null, reason);
}

/// <summary>Validates uploaded images by content and re-encodes them (PLAN D-10, §8 S7).</summary>
public interface IImageProcessor
{
    /// <summary>
    /// Accepts PNG or JPEG only (magic bytes and a full decode), within the pixel limits, and returns a fresh PNG. Re-encoding
    /// drops metadata and anything appended to the original file.
    /// </summary>
    ImageProcessingResult ToSafePng(byte[] content, int maxWidth, int maxHeight);
}
