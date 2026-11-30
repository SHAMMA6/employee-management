using System.Text;
using SkiaSharp;

namespace EmployeeManagement.Tests.Samples;

/// <summary>Test images generated in code, so no binary fixtures are needed (PLAN §10.1 signature cases).</summary>
public static class TestImages
{
    public static byte[] Png(int width = 300, int height = 100) => Encode(width, height, SKEncodedImageFormat.Png);

    public static byte[] Jpeg(int width = 300, int height = 100) => Encode(width, height, SKEncodedImageFormat.Jpeg);

    /// <summary>A text file renamed to <c>.png</c>.</summary>
    public static byte[] TextFile() => Encoding.UTF8.GetBytes("this is not an image, it only has a .png name");

    /// <summary>A valid PNG signature followed by garbage.</summary>
    public static byte[] CorruptPng() =>
        [.. Png().AsSpan(0, 16), .. Encoding.UTF8.GetBytes("garbage garbage garbage garbage")];

    /// <summary>A real PNG with a script appended after the image data (polyglot).</summary>
    public static byte[] PolyglotPng() => [.. Png(), .. Encoding.UTF8.GetBytes(PolyglotPayload)];

    public const string PolyglotPayload = "<script>alert('polyglot')</script>";

    /// <summary>Random bytes (incompressible) so the file really is larger than <paramref name="bytes"/>.</summary>
    public static byte[] Oversized(int bytes)
    {
        var header = Png(10, 10);
        var noise = new byte[bytes];
        Random.Shared.NextBytes(noise);
        return [.. header, .. noise];
    }

    public static bool IsPng(byte[] content) =>
        content.Length > 8 && content.AsSpan().StartsWith(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A });

    private static byte[] Encode(int width, int height, SKEncodedImageFormat format)
    {
        using var bitmap = new SKBitmap(width, height);
        using (var canvas = new SKCanvas(bitmap))
        {
            canvas.Clear(SKColors.White);
            using var paint = new SKPaint { Color = SKColors.Navy, StrokeWidth = 3, IsAntialias = true };
            canvas.DrawLine(5, height / 2f, width - 5, height / 3f, paint);
        }

        using var data = bitmap.Encode(format, 90);
        return data.ToArray();
    }
}
