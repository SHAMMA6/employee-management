using EmployeeManagement.Application.Abstractions;
using SkiaSharp;

namespace EmployeeManagement.Infrastructure.Files;

/// <summary>
/// Content-based image validation with SkiaSharp (PLAN D-10, §8 S7): magic bytes, a codec that agrees with them, pixel
/// limits checked from the header <em>before</em> decoding (no decompression bombs), a complete decode, and a re-encode to
/// PNG that drops metadata and any bytes appended to the original (polyglots).
/// </summary>
internal sealed class SkiaImageProcessor : IImageProcessor
{
    private static readonly byte[] PngSignature = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];
    private static readonly byte[] JpegSignature = [0xFF, 0xD8, 0xFF];

    public ImageProcessingResult ToSafePng(byte[] content, int maxWidth, int maxHeight)
    {
        ArgumentNullException.ThrowIfNull(content);

        var isPng = content.AsSpan().StartsWith(PngSignature);
        var isJpeg = content.AsSpan().StartsWith(JpegSignature);
        if (!isPng && !isJpeg)
        {
            return ImageProcessingResult.Rejected(ImageRejection.UnsupportedFormat);
        }

        using var data = SKData.CreateCopy(content);
        using var codec = SKCodec.Create(data);
        if (codec is null)
        {
            return ImageProcessingResult.Rejected(ImageRejection.Corrupt);
        }

        var expectedFormat = isPng ? SKEncodedImageFormat.Png : SKEncodedImageFormat.Jpeg;
        if (codec.EncodedFormat != expectedFormat)
        {
            return ImageProcessingResult.Rejected(ImageRejection.UnsupportedFormat);
        }

        var (width, height) = (codec.Info.Width, codec.Info.Height);
        if (width <= 0 || height <= 0)
        {
            return ImageProcessingResult.Rejected(ImageRejection.Corrupt);
        }

        if (width > maxWidth || height > maxHeight)
        {
            return ImageProcessingResult.Rejected(ImageRejection.DimensionsTooLarge);
        }

        var target = new SKImageInfo(width, height, SKColorType.Rgba8888, SKAlphaType.Premul);
        using var bitmap = new SKBitmap(target);
        if (codec.GetPixels(target, bitmap.GetPixels()) != SKCodecResult.Success)
        {
            return ImageProcessingResult.Rejected(ImageRejection.Corrupt);
        }

        using var encoded = bitmap.Encode(SKEncodedImageFormat.Png, 100);
        return encoded is null
            ? ImageProcessingResult.Rejected(ImageRejection.Corrupt)
            : ImageProcessingResult.Valid(encoded.ToArray());
    }
}
