using System.Text.RegularExpressions;
using EmployeeManagement.Application.Abstractions;
using EmployeeManagement.Application.Options;
using Microsoft.Extensions.Options;

namespace EmployeeManagement.Infrastructure.Files;

/// <summary>
/// Stores files in <c>Signatures:StoragePath</c>, outside the web root (PLAN D-10, §8 S8). Names are random
/// (<c>{guid:N}.png</c>) and every key is checked against that exact format before touching the disk, so a crafted key such
/// as <c>../../appsettings.json</c> can never be read or deleted.
/// </summary>
internal sealed partial class LocalFileStorage : IFileStorage
{
    private readonly string _root;

    public LocalFileStorage(IOptions<SignatureOptions> options, string contentRoot)
    {
        ArgumentNullException.ThrowIfNull(options);
        var path = options.Value.StoragePath;
        _root = Path.GetFullPath(Path.IsPathRooted(path) ? path : Path.Combine(contentRoot, path));
    }

    public static bool IsValidKey(string? key) => key is not null && KeyPattern().IsMatch(key);

    public async Task<string> SavePngAsync(byte[] content, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(content);
        Directory.CreateDirectory(_root);
        var key = $"{Guid.NewGuid():N}.png";
        await File.WriteAllBytesAsync(Path.Combine(_root, key), content, cancellationToken);
        return key;
    }

    public async Task<byte[]?> ReadAsync(string key, CancellationToken cancellationToken)
    {
        if (!IsValidKey(key))
        {
            return null;
        }

        var path = Path.Combine(_root, key);
        return File.Exists(path) ? await File.ReadAllBytesAsync(path, cancellationToken) : null;
    }

    public Task DeleteAsync(string key, CancellationToken cancellationToken)
    {
        if (IsValidKey(key))
        {
            try
            {
                File.Delete(Path.Combine(_root, key));
            }
            catch (IOException)
            {
                // Best effort: an orphaned file is harmless and never referenced again.
            }
            catch (UnauthorizedAccessException)
            {
                // Same as above.
            }
        }

        return Task.CompletedTask;
    }

    [GeneratedRegex("^[a-f0-9]{32}\\.png$", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 1000)]
    private static partial Regex KeyPattern();
}
