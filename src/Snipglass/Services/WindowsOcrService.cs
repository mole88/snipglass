using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Windows.Globalization;
using Windows.Graphics.Imaging;
using Windows.Storage.Streams;
using Snipglass.Models;
using Snipglass.Resources;
using WinOcrEngine = Windows.Media.Ocr.OcrEngine;
using WinOcrLine = Windows.Media.Ocr.OcrLine;
using WinOcrResult = Windows.Media.Ocr.OcrResult;
using WinOcrWord = Windows.Media.Ocr.OcrWord;

namespace Snipglass.Services;

// F4.2 preprocessing constants, kept in one place so they can be tuned.
public static class OcrTuning
{
    public const int UpscaleFactor = 2;
    public const int PaddingPixels = 12;
}

public sealed class WindowsOcrService : IOcrService
{
    private readonly Dictionary<string, WinOcrEngine> _engines = new(StringComparer.OrdinalIgnoreCase);

    public IReadOnlyList<OcrLanguage> GetAvailableLanguages()
    {
        return WinOcrEngine.AvailableRecognizerLanguages
            .Select(l => new OcrLanguage(l.LanguageTag, l.DisplayName))
            .OrderBy(l => l.DisplayName, StringComparer.CurrentCulture)
            .ToList();
    }

    public async Task<OcrOutcome> RecognizeAsync(BitmapSource fragment, string? languageTag,
        CancellationToken cancellationToken)
    {
        try
        {
            cancellationToken.ThrowIfCancellationRequested();

            var engine = GetEngine(languageTag);
            if (engine is null)
            {
                return OcrOutcome.Failure(
                    string.IsNullOrWhiteSpace(languageTag)
                        ? Strings.Ocr_LanguageNotInstalled
                        : Strings.OcrLanguageNotInstalled(languageTag));
            }

            var prepared = Preprocess(fragment);

            using var bitmap = CreateSoftwareBitmap(prepared);
            var result = await engine.RecognizeAsync(bitmap).AsTask(cancellationToken).ConfigureAwait(true);

            var lines = MapLines(result);
            var text = TextFormatter.AsOnScreen(lines);
            return OcrOutcome.FromLines(lines, text);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            Log.Error("OCR failed", ex);
            return OcrOutcome.Failure(Strings.Ocr_Failed);
        }
    }

    private WinOcrEngine? GetEngine(string? languageTag)
    {
        if (string.IsNullOrWhiteSpace(languageTag))
        {
            return WinOcrEngine.TryCreateFromUserProfileLanguages();
        }

        if (_engines.TryGetValue(languageTag, out var cached))
        {
            return cached;
        }

        var language = new Language(languageTag);
        var engine = WinOcrEngine.TryCreateFromLanguage(language);
        if (engine is not null)
        {
            _engines[languageTag] = engine;
        }

        return engine;
    }

    private static IReadOnlyList<OcrLine> MapLines(WinOcrResult result)
    {
        var lines = new List<OcrLine>(result.Lines.Count);
        foreach (WinOcrLine line in result.Lines)
        {
            var words = new List<OcrWord>(line.Words.Count);
            foreach (WinOcrWord word in line.Words)
            {
                var r = word.BoundingRect;
                words.Add(new OcrWord(word.Text, new Rect(r.X, r.Y, r.Width, r.Height)));
            }

            lines.Add(new OcrLine(ToText(words), words));
        }

        return lines;
    }

    private static string ToText(IReadOnlyList<OcrWord> words) =>
        string.Join(' ', words.Select(w => w.Text));

    // F4.2: upscale x2 (when within engine limit), pad with the average border colour.
    private static BitmapSource Preprocess(BitmapSource source)
    {
        var maxDimension = (int)WinOcrEngine.MaxImageDimension;
        var scale = OcrTuning.UpscaleFactor;

        if (source.PixelWidth * scale > maxDimension || source.PixelHeight * scale > maxDimension)
        {
            var shrink = Math.Min((double)maxDimension / source.PixelWidth, (double)maxDimension / source.PixelHeight);
            scale = Math.Max(1, (int)Math.Floor(shrink));
        }

        BitmapSource scaled = source;
        if (scale > 1)
        {
            scaled = new TransformedBitmap(source, new ScaleTransform(scale, scale));
            scaled.Freeze();
        }

        var bgra = new FormatConvertedBitmap(scaled, PixelFormats.Bgra32, null, 0);
        bgra.Freeze();

        var scaledWidth = bgra.PixelWidth;
        var scaledHeight = bgra.PixelHeight;
        var padding = OcrTuning.PaddingPixels;

        var srcStride = scaledWidth * 4;
        var src = new byte[srcStride * scaledHeight];
        bgra.CopyPixels(src, srcStride, 0);

        var background = AverageBorderColor(src, scaledWidth, scaledHeight);
        var fillB = background.B;
        var fillG = background.G;
        var fillR = background.R;

        var paddedWidth = scaledWidth + padding * 2;
        var paddedHeight = scaledHeight + padding * 2;
        var paddedStride = paddedWidth * 4;
        var buffer = new byte[paddedStride * paddedHeight];

        for (var i = 0; i < buffer.Length; i += 4)
        {
            buffer[i] = fillB;
            buffer[i + 1] = fillG;
            buffer[i + 2] = fillR;
            buffer[i + 3] = 0xFF;
        }

        for (var y = 0; y < scaledHeight; y++)
        {
            var dstOffset = (y + padding) * paddedStride + padding * 4;
            System.Buffer.BlockCopy(src, y * srcStride, buffer, dstOffset, srcStride);
        }

        var padded = BitmapSource.Create(paddedWidth, paddedHeight, 96, 96, PixelFormats.Bgra32, null,
            buffer, paddedStride);
        padded.Freeze();
        return padded;
    }

    private static System.Windows.Media.Color AverageBorderColor(byte[] pixels, int width, int height)
    {
        var stride = width * 4;
        long r = 0, g = 0, b = 0, count = 0;
        void Sample(int x, int y)
        {
            var index = y * stride + x * 4;
            b += pixels[index];
            g += pixels[index + 1];
            r += pixels[index + 2];
            count++;
        }

        for (var x = 0; x < width; x++)
        {
            Sample(x, 0);
            Sample(x, height - 1);
        }

        for (var y = 1; y < height - 1; y++)
        {
            Sample(0, y);
            Sample(width - 1, y);
        }

        if (count == 0)
        {
            return Colors.White;
        }

        return Color.FromRgb((byte)(r / count), (byte)(g / count), (byte)(b / count));
    }

    private static SoftwareBitmap CreateSoftwareBitmap(BitmapSource source)
    {
        var converted = new FormatConvertedBitmap(source, PixelFormats.Bgra32, null, 0);
        converted.Freeze();

        var width = converted.PixelWidth;
        var height = converted.PixelHeight;
        var stride = width * 4;
        var pixels = new byte[stride * height];
        converted.CopyPixels(pixels, stride, 0);

        using var writer = new DataWriter();
        writer.WriteBytes(pixels);
        var buffer = writer.DetachBuffer();

        return SoftwareBitmap.CreateCopyFromBuffer(buffer, BitmapPixelFormat.Bgra8, width, height,
            BitmapAlphaMode.Premultiplied);
    }
}
