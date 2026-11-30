using EmployeeManagement.Application.Abstractions;
using EmployeeManagement.Application.Common;
using EmployeeManagement.Application.Employees;
using EmployeeManagement.Application.Options;
using Microsoft.Extensions.Options;

namespace EmployeeManagement.Application.Signatures;

/// <summary>
/// Signature upload, replacement, removal and download (PLAN D-10, §8 S7/S8). Validation order: size → extension and
/// content type → magic bytes + full decode + pixel limits. The stored file is always a fresh PNG under a random name.
/// </summary>
public sealed class SignatureService(
    IEmployeeRepository employees,
    IUnitOfWork unitOfWork,
    IFileStorage storage,
    IImageProcessor imageProcessor,
    ICurrentUser currentUser,
    IOptions<SignatureOptions> options)
{
    private static readonly string[] AllowedExtensions = [".png", ".jpg", ".jpeg"];
    private static readonly string[] AllowedContentTypes = ["image/png", "image/jpeg", "image/jpg"];

    /// <summary>Admin upload: creates or replaces the signature.</summary>
    public Task<Result<SignatureInfo>> UploadForEmployeeAsync(Guid employeeId, SignatureUpload upload, CancellationToken cancellationToken) =>
        UploadAsync(employeeId, upload, allowReplace: true, cancellationToken);

    /// <summary>Employee self-service upload: allowed only while no signature exists.</summary>
    public Task<Result<SignatureInfo>> UploadForCurrentUserAsync(SignatureUpload upload, CancellationToken cancellationToken) =>
        currentUser.EmployeeId is { } employeeId
            ? UploadAsync(employeeId, upload, allowReplace: false, cancellationToken)
            : Task.FromResult(Result<SignatureInfo>.Failure(EmployeeErrors.NotFound));

    public async Task<Result> RemoveAsync(Guid employeeId, CancellationToken cancellationToken)
    {
        if (await employees.GetByIdAsync(employeeId, cancellationToken) is not { } employee)
        {
            return EmployeeErrors.NotFound;
        }

        if (employee.RemoveSignature() is not { } removedKey)
        {
            return SignatureErrors.NotFound;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken); // audited as SignatureRemoved
        await storage.DeleteAsync(removedKey, CancellationToken.None);
        return Result.Success();
    }

    public async Task<Result<byte[]>> GetAsync(Guid employeeId, CancellationToken cancellationToken)
    {
        if (await employees.GetByIdAsync(employeeId, cancellationToken) is not { } employee)
        {
            return EmployeeErrors.NotFound;
        }

        return employee.SignaturePath is { } key && await storage.ReadAsync(key, cancellationToken) is { } content
            ? content
            : SignatureErrors.NotFound;
    }

    public Task<Result<byte[]>> GetForCurrentUserAsync(CancellationToken cancellationToken) =>
        currentUser.EmployeeId is { } employeeId
            ? GetAsync(employeeId, cancellationToken)
            : Task.FromResult(Result<byte[]>.Failure(EmployeeErrors.NotFound));

    private async Task<Result<SignatureInfo>> UploadAsync(
        Guid employeeId,
        SignatureUpload upload,
        bool allowReplace,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(upload);
        var limits = options.Value;

        if (await employees.GetByIdAsync(employeeId, cancellationToken) is not { } employee)
        {
            return EmployeeErrors.NotFound;
        }

        if (!allowReplace && employee.HasSignature)
        {
            return SignatureErrors.AlreadyExists;
        }

        if (upload.Length > limits.MaxBytes)
        {
            return SignatureErrors.TooLarge(limits.MaxBytes);
        }

        var extension = Path.GetExtension(upload.FileName).ToLowerInvariant();
        if (!AllowedExtensions.Contains(extension) || !AllowedContentTypes.Contains(upload.ContentType.ToLowerInvariant()))
        {
            return SignatureErrors.InvalidFile;
        }

        var content = await ReadBoundedAsync(upload.Content, limits.MaxBytes, cancellationToken);
        if (content is null)
        {
            return SignatureErrors.TooLarge(limits.MaxBytes);
        }

        var processed = imageProcessor.ToSafePng(content, limits.MaxWidth, limits.MaxHeight);
        if (!processed.IsValid)
        {
            return processed.Rejection == ImageRejection.DimensionsTooLarge
                ? SignatureErrors.DimensionsTooLarge(limits.MaxWidth, limits.MaxHeight)
                : SignatureErrors.InvalidFile;
        }

        var newKey = await storage.SavePngAsync(processed.Png!, cancellationToken);
        string? previousKey;
        try
        {
            previousKey = employee.SetSignature(newKey);
            await unitOfWork.SaveChangesAsync(cancellationToken); // audited as SignatureChanged
        }
        catch
        {
            await storage.DeleteAsync(newKey, CancellationToken.None);
            throw;
        }

        // Only after the commit: the old file is no longer referenced (best effort).
        if (previousKey is not null)
        {
            await storage.DeleteAsync(previousKey, CancellationToken.None);
        }

        return new SignatureInfo(true, employee.UpdatedAtUtc);
    }

    /// <summary>Reads at most <paramref name="maxBytes"/>; returns null when the stream is longer than declared.</summary>
    private static async Task<byte[]?> ReadBoundedAsync(Stream stream, long maxBytes, CancellationToken cancellationToken)
    {
        using var buffer = new MemoryStream();
        var chunk = new byte[81920];
        int read;
        while ((read = await stream.ReadAsync(chunk, cancellationToken)) > 0)
        {
            if (buffer.Length + read > maxBytes)
            {
                return null;
            }

            await buffer.WriteAsync(chunk.AsMemory(0, read), cancellationToken);
        }

        return buffer.ToArray();
    }
}
