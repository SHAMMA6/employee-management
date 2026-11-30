using SkiaSharp;

namespace EmployeeManagement.Infrastructure.Files;

/// <summary>
/// Draws a deterministic scribble that looks like a handwritten signature, for demo data only. Uses paths, not text, so it
/// works on slim Linux images without fonts.
/// </summary>
internal static class DemoSignatureRenderer
{
    public static byte[] Render(Random random)
    {
        ArgumentNullException.ThrowIfNull(random);
        const int width = 480;
        const int height = 160;

        using var surface = SKSurface.Create(new SKImageInfo(width, height, SKColorType.Rgba8888, SKAlphaType.Premul));
        var canvas = surface.Canvas;
        canvas.Clear(SKColors.Transparent);

        using var paint = new SKPaint
        {
            Color = new SKColor(0x05, 0x2D, 0x49), // spec navy
            StrokeWidth = 3.5f,
            IsAntialias = true,
            Style = SKPaintStyle.Stroke,
            StrokeCap = SKStrokeCap.Round,
            StrokeJoin = SKStrokeJoin.Round,
        };

        using var path = new SKPath();
        var x = 30f;
        var y = 90f + Next(random, -15, 15);
        path.MoveTo(x, y);
        while (x < width - 80)
        {
            var step = Next(random, 35, 70);
            path.CubicTo(
                x + (step / 3), y - Next(random, 20, 60),
                x + (2 * step / 3), y + Next(random, 10, 50),
                x + step, y + Next(random, -20, 20));
            x += step;
            y = Math.Clamp(y + Next(random, -10, 10), 50, 120);
        }

        canvas.DrawPath(path, paint);
        canvas.DrawLine(40, 135, width - 60, 130 + Next(random, -4, 4), paint); // underline flourish

        using var image = surface.Snapshot();
        using var bitmap = SKBitmap.FromImage(image);
        using var png = bitmap.Encode(SKEncodedImageFormat.Png, 100);
        return png.ToArray();
    }

    private static float Next(Random random, int min, int max) => random.Next(min, max);
}
