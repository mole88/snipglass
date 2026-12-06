using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Snipglass.Services;

/// <summary>
/// A still image of what lies behind a glass surface, in physical screen coordinates.
/// The blurred version is computed once on the CPU, so moving a glass window only
/// changes which part of a small image is shown (no per-frame blur).
/// </summary>
public sealed class GlassBackdrop
{
    public const int DefaultMaxWidth = 960;

    // The blurred image is this many times smaller than the screen; bilinear upscaling adds extra softness.
    private const int BlurDownscale = 6;
    private const int BlurRadius = 3;
    private const int BlurPasses = 3;
    private const double Saturation = 1.35;

    private BitmapSource? _blurred;

    public GlassBackdrop(BitmapSource image, Int32Rect screenBounds)
    {
        Image = image;
        ScreenBounds = screenBounds;
    }

    public BitmapSource Image { get; }

    // Physical-pixel screen rectangle the image covers.
    public Int32Rect ScreenBounds { get; }

    public double ScaleX => ScreenBounds.Width <= 0 ? 1 : Image.PixelWidth / (double)ScreenBounds.Width;

    public double ScaleY => ScreenBounds.Height <= 0 ? 1 : Image.PixelHeight / (double)ScreenBounds.Height;

    /// <summary>Small, blurred and slightly more saturated copy of <see cref="Image"/>, built on first use.</summary>
    public BitmapSource Blurred => _blurred ??= CreateBlurred(Image, ScreenBounds);

    /// <summary>Maps a physical screen rectangle to pixel coordinates of <paramref name="image"/>.</summary>
    public Rect ToImageRect(Rect screenRect, BitmapSource image)
    {
        var sx = ScreenBounds.Width <= 0 ? 1 : image.PixelWidth / (double)ScreenBounds.Width;
        var sy = ScreenBounds.Height <= 0 ? 1 : image.PixelHeight / (double)ScreenBounds.Height;
        return new Rect(
            (screenRect.X - ScreenBounds.X) * sx,
            (screenRect.Y - ScreenBounds.Y) * sy,
            screenRect.Width * sx,
            screenRect.Height * sy);
    }

    /// <summary>
    /// Builds a small, independent copy of a snapshot so the full-resolution capture can be released.
    /// </summary>
    public static GlassBackdrop FromSnapshot(BitmapSource snapshot, Int32Rect screenBounds, int maxWidth = DefaultMaxWidth)
    {
        var (pixels, width, height) = ReadScaled(snapshot, Math.Min(1.0, maxWidth / (double)Math.Max(1, snapshot.PixelWidth)));
        var backdrop = new GlassBackdrop(Create(pixels, width, height), screenBounds);
        _ = backdrop.Blurred; // build now, while the snapshot is still in memory
        return backdrop;
    }

    /// <summary>
    /// Crops and blurs only a small sub-region of a monitor snapshot (e.g. behind the fixed overlay hint pill),
    /// fast enough (&lt;1 ms) to run synchronously before the window is shown.
    /// </summary>
    public static GlassBackdrop FromSnapshotRegion(BitmapSource snapshot, Int32Rect monitorBounds, Int32Rect localRegion)
    {
        var x = Math.Clamp(localRegion.X, 0, Math.Max(0, snapshot.PixelWidth - 1));
        var y = Math.Clamp(localRegion.Y, 0, Math.Max(0, snapshot.PixelHeight - 1));
        var w = Math.Clamp(localRegion.Width, 1, snapshot.PixelWidth - x);
        var h = Math.Clamp(localRegion.Height, 1, snapshot.PixelHeight - y);
        var cropped = new CroppedBitmap(snapshot, new Int32Rect(x, y, w, h));
        cropped.Freeze();

        var regionScreenBounds = new Int32Rect(monitorBounds.X + x, monitorBounds.Y + y, w, h);
        var backdrop = new GlassBackdrop(cropped, regionScreenBounds);
        _ = backdrop.Blurred;
        return backdrop;
    }

    /// <summary>
    /// Captures the monitor under <paramref name="area"/> right now. Returns null if capture fails.
    /// </summary>
    public static GlassBackdrop? TryCapture(Int32Rect area)
    {
        try
        {
            using var capture = new ScreenCaptureService();
            var monitors = capture.GetMonitors();
            if (monitors.Count == 0)
            {
                return null;
            }

            var cx = area.X + area.Width / 2;
            var cy = area.Y + area.Height / 2;
            var monitor = monitors.FirstOrDefault(m => m.Contains(cx, cy)) ?? monitors[0];
            return FromSnapshot(capture.CaptureMonitor(monitor), monitor.Bounds);
        }
        catch (Exception ex)
        {
            Log.Error("Glass backdrop capture failed", ex);
            return null;
        }
    }

    private static BitmapSource CreateBlurred(BitmapSource image, Int32Rect screenBounds)
    {
        var targetWidth = Math.Max(48, screenBounds.Width / BlurDownscale);
        var scale = Math.Min(1.0, targetWidth / (double)Math.Max(1, image.PixelWidth));
        var (pixels, width, height) = ReadScaled(image, scale);

        var buffer = new byte[pixels.Length];
        for (var pass = 0; pass < BlurPasses; pass++)
        {
            BoxBlurHorizontal(pixels, buffer, width, height, BlurRadius);
            BoxBlurVertical(buffer, pixels, width, height, BlurRadius);
        }

        Saturate(pixels, Saturation);
        return Create(pixels, width, height);
    }

    private static (byte[] Pixels, int Width, int Height) ReadScaled(BitmapSource source, double scale)
    {
        BitmapSource scaled = source;
        if (scale < 1.0)
        {
            scaled = new TransformedBitmap(source, new ScaleTransform(scale, scale));
        }

        var bgra = new FormatConvertedBitmap(scaled, PixelFormats.Bgra32, null, 0);
        var width = bgra.PixelWidth;
        var height = bgra.PixelHeight;
        var pixels = new byte[width * height * 4];
        bgra.CopyPixels(pixels, width * 4, 0);
        return (pixels, width, height);
    }

    private static BitmapSource Create(byte[] pixels, int width, int height)
    {
        var bitmap = BitmapSource.Create(width, height, 96, 96, PixelFormats.Bgra32, null, pixels, width * 4);
        bitmap.Freeze();
        return bitmap;
    }

    // Running-sum box blur with clamped edges; three passes approximate a Gaussian.
    private static void BoxBlurHorizontal(byte[] src, byte[] dst, int width, int height, int radius)
    {
        var window = radius * 2 + 1;
        for (var y = 0; y < height; y++)
        {
            var row = y * width * 4;
            for (var c = 0; c < 3; c++)
            {
                var sum = 0;
                for (var i = -radius; i <= radius; i++)
                {
                    sum += src[row + Math.Clamp(i, 0, width - 1) * 4 + c];
                }

                for (var x = 0; x < width; x++)
                {
                    dst[row + x * 4 + c] = (byte)(sum / window);
                    var add = Math.Min(x + radius + 1, width - 1);
                    var remove = Math.Max(x - radius, 0);
                    sum += src[row + add * 4 + c] - src[row + remove * 4 + c];
                }
            }

            for (var x = 0; x < width; x++)
            {
                dst[row + x * 4 + 3] = 255;
            }
        }
    }

    private static void BoxBlurVertical(byte[] src, byte[] dst, int width, int height, int radius)
    {
        var window = radius * 2 + 1;
        var stride = width * 4;
        for (var x = 0; x < width; x++)
        {
            var column = x * 4;
            for (var c = 0; c < 3; c++)
            {
                var sum = 0;
                for (var i = -radius; i <= radius; i++)
                {
                    sum += src[Math.Clamp(i, 0, height - 1) * stride + column + c];
                }

                for (var y = 0; y < height; y++)
                {
                    dst[y * stride + column + c] = (byte)(sum / window);
                    var add = Math.Min(y + radius + 1, height - 1);
                    var remove = Math.Max(y - radius, 0);
                    sum += src[add * stride + column + c] - src[remove * stride + column + c];
                }
            }

            for (var y = 0; y < height; y++)
            {
                dst[y * stride + column + 3] = 255;
            }
        }
    }

    private static void Saturate(byte[] pixels, double amount)
    {
        for (var i = 0; i < pixels.Length; i += 4)
        {
            double b = pixels[i], g = pixels[i + 1], r = pixels[i + 2];
            var luma = 0.2126 * r + 0.7152 * g + 0.0722 * b;
            pixels[i] = (byte)Math.Clamp(luma + (b - luma) * amount, 0, 255);
            pixels[i + 1] = (byte)Math.Clamp(luma + (g - luma) * amount, 0, 255);
            pixels[i + 2] = (byte)Math.Clamp(luma + (r - luma) * amount, 0, 255);
        }
    }
}
