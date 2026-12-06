// tests/Snipglass.Tests/LocalOcrServiceTests.cs
using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Snipglass.Models;
using Snipglass.Services;

namespace Snipglass.Tests;

public class LocalOcrServiceTests
{
    [Theory]
    [InlineData(null, null)]
    [InlineData("", null)]
    [InlineData("   ", null)]
    [InlineData("auto", null)]
    [InlineData("AUTO", null)]
    [InlineData("ru+en", LocalOcrService.RuEnTag)]
    [InlineData("ru", LocalOcrService.RuEnTag)]
    [InlineData("ru-RU", LocalOcrService.RuEnTag)]
    [InlineData("uk-UA", LocalOcrService.RuEnTag)]
    [InlineData("en", LocalOcrService.EnTag)]
    [InlineData("en-US", LocalOcrService.EnTag)]
    [InlineData("en-GB", LocalOcrService.EnTag)]
    [InlineData("latin", LocalOcrService.EnTag)]
    [InlineData("ja-JP", "ja-JP")]
    public void NormalizeLanguageTag_maps_tags_predictably(string? input, string? expected)
    {
        Assert.Equal(expected, LocalOcrService.NormalizeLanguageTag(input));
    }

    [Theory]
    [InlineData("Сборка и тecты", "Сборка и тесты")]
    [InlineData("Debug и Rеlеаsе", "Debug и Release")]
    [InlineData("c моей стороны", "с моей стороны")]
    [InlineData("introduces а unified", "introduces a unified")]
    [InlineData("3D-мoдeль", "3D-модель")]
    public void NormalizeHomoglyphs_fixes_cross_script_lookalikes(string input, string expected)
    {
        Assert.Equal(expected, LocalOcrService.NormalizeHomoglyphs(input));
    }

    [Fact]
    public void BuildLines_merges_same_row_phrases_and_separates_table_columns()
    {
        var b1 = Block("Worked for", 30, 56, 90, 20);
        var b2 = Block("5m > 0 3/3 steps", 126, 57, 130, 20);
        var c1 = Block("Snipglass.dll", 10, 100, 110, 20);
        var c2 = Block("05.12.2026 7:13", 320, 101, 120, 20);

        var lines = LocalOcrService.BuildLines([c2, b2, c1, b1]);

        Assert.Equal(2, lines.Count);
        Assert.Equal("Worked for 5m > 0 3/3 steps", lines[0].Text);
        Assert.Equal("Snipglass.dll\t05.12.2026 7:13", lines[1].Text);
    }

    [Fact]
    public async Task RecognizeAsync_auto_recognizes_mixed_russian_and_english_sample()
    {
        var samplePath = FindRepoSample(System.IO.Path.Combine("tests", "assets", "ocr_ru.png"));
        var bitmap = new BitmapImage();
        bitmap.BeginInit();
        bitmap.CacheOption = BitmapCacheOption.OnLoad;
        bitmap.UriSource = new Uri(samplePath, UriKind.Absolute);
        bitmap.EndInit();
        bitmap.Freeze();

        using var ocr = new LocalOcrService();
        var outcome = await ocr.RecognizeAsync(bitmap, languageTag: null, CancellationToken.None);

        Assert.True(outcome.IsSuccess, outcome.ErrorMessage);
        Assert.Contains("Съешь же ещё этих мягких французских булок, да выпей чаю.", outcome.Text);
        Assert.Contains("В чащах юга жил бы цитрус? Да, но фальшивый экземпляр!", outcome.Text);
        Assert.Contains("Широкая электрификация южных губерний даст мощный толчок.", outcome.Text);
        Assert.Contains("The quick brown fox jumps over the lazy dog.", outcome.Text);
        Assert.Contains("Настройки сохранены. Проверьте подключение к сети.", outcome.Text);
        Assert.Contains("Съешь ещё булочек и выпей чаю с мёдом.", outcome.Text);
    }

    [Fact]
    public async Task RecognizeAsync_auto_recognizes_dark_mode_bilingual_ui_text()
    {
        var darkBanner = RenderTextBitmap(
            "Сборка и тесты (66/66), Debug и Release запущены.",
            background: Color.FromRgb(18, 18, 22),
            foreground: Color.FromRgb(238, 240, 244));

        using var ocr = new LocalOcrService();
        var outcome = await ocr.RecognizeAsync(darkBanner, languageTag: null, CancellationToken.None);

        Assert.True(outcome.IsSuccess, outcome.ErrorMessage);
        Assert.Contains("Сборка и тесты", outcome.Text);
        Assert.Contains("(66/66)", outcome.Text);
        Assert.Contains("Debug", outcome.Text);
        Assert.Contains("Release", outcome.Text);
        Assert.Contains("запущены", outcome.Text);
    }

    private static DetectedTextBlock Block(string text, double x, double y, double w, double h)
    {
        var rect = new Rect(x, y, w, h);
        return new DetectedTextBlock(text, rect, [new OcrWord(text, rect)]);
    }

    private static string FindRepoSample(string fileName)
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            var candidate = Path.Combine(dir.FullName, fileName);
            if (File.Exists(candidate))
            {
                return candidate;
            }

            dir = dir.Parent;
        }

        throw new FileNotFoundException($"Sample image '{fileName}' not found from {AppContext.BaseDirectory}");
    }

    private static BitmapSource RenderTextBitmap(string text, Color background, Color foreground)
    {
        BitmapSource? result = null;
        var thread = new Thread(() =>
        {
            var formatted = new FormattedText(
                text,
                CultureInfo.GetCultureInfo("ru-RU"),
                FlowDirection.LeftToRight,
                new Typeface(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.Normal, FontStretches.Normal),
                18,
                new SolidColorBrush(foreground),
                1.25);

            var width = (int)Math.Ceiling(formatted.Width) + 48;
            var height = (int)Math.Ceiling(formatted.Height) + 36;

            var visual = new DrawingVisual();
            using (var dc = visual.RenderOpen())
            {
                dc.DrawRectangle(new SolidColorBrush(background), null, new Rect(0, 0, width, height));
                dc.DrawText(formatted, new Point(24, 18));
            }

            var rtb = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
            rtb.Render(visual);
            rtb.Freeze();
            result = rtb;
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        return result!;
    }
}
