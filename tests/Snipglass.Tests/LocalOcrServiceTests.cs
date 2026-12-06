// tests/Snipglass.Tests/LocalOcrServiceTests.cs
using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.ML.OnnxRuntime;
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
    [InlineData("cyrillic", LocalOcrService.RuEnTag)]
    [InlineData("ru", LocalOcrService.RuEnTag)]
    [InlineData("ru-RU", LocalOcrService.RuEnTag)]
    [InlineData("uk-UA", LocalOcrService.RuEnTag)]
    [InlineData("be-BY", LocalOcrService.RuEnTag)]
    [InlineData("bg-BG", LocalOcrService.RuEnTag)]
    [InlineData("sr-Cyrl-RS", LocalOcrService.RuEnTag)]
    [InlineData("sr", LocalOcrService.RuEnTag)]
    [InlineData("mk-MK", LocalOcrService.RuEnTag)]
    [InlineData("kk-KZ", LocalOcrService.RuEnTag)]
    [InlineData("sr-Latn", LocalOcrService.LatinTag)]
    [InlineData("sr-Latn-RS", LocalOcrService.LatinTag)]
    [InlineData("sr_Latn", LocalOcrService.LatinTag)]
    [InlineData("en", LocalOcrService.LatinTag)]
    [InlineData("en-US", LocalOcrService.LatinTag)]
    [InlineData("en-GB", LocalOcrService.LatinTag)]
    [InlineData("latin", LocalOcrService.LatinTag)]
    [InlineData("de", LocalOcrService.LatinTag)]
    [InlineData("de-DE", LocalOcrService.LatinTag)]
    [InlineData("fr-FR", LocalOcrService.LatinTag)]
    [InlineData("es-ES", LocalOcrService.LatinTag)]
    [InlineData("pt-BR", LocalOcrService.LatinTag)]
    [InlineData("it-IT", LocalOcrService.LatinTag)]
    [InlineData("pl-PL", LocalOcrService.LatinTag)]
    [InlineData("tr-TR", LocalOcrService.LatinTag)]
    [InlineData("nl-NL", LocalOcrService.LatinTag)]
    [InlineData("cs-CZ", LocalOcrService.LatinTag)]
    [InlineData("cjk", LocalOcrService.CjkTag)]
    [InlineData("ch", LocalOcrService.CjkTag)]
    [InlineData("chinese", LocalOcrService.CjkTag)]
    [InlineData("japanese", LocalOcrService.CjkTag)]
    [InlineData("jp", LocalOcrService.CjkTag)]
    [InlineData("zh", LocalOcrService.CjkTag)]
    [InlineData("zh-CN", LocalOcrService.CjkTag)]
    [InlineData("zh-TW", LocalOcrService.CjkTag)]
    [InlineData("zh-Hans", LocalOcrService.CjkTag)]
    [InlineData("ja", LocalOcrService.CjkTag)]
    [InlineData("ja-JP", LocalOcrService.CjkTag)]
    [InlineData("ko", LocalOcrService.KoreanTag)]
    [InlineData("ko-KR", LocalOcrService.KoreanTag)]
    [InlineData("korean", LocalOcrService.KoreanTag)]
    [InlineData("ar-SA", "ar-SA")]
    [InlineData("el-GR", "el-GR")]
    [InlineData("th-TH", "th-TH")]
    [InlineData("vi-VN", "vi-VN")]
    [InlineData("ro-RO", "ro-RO")]
    [InlineData("he-IL", "he-IL")]
    public void NormalizeLanguageTag_maps_tags_predictably(string? input, string? expected)
    {
        Assert.Equal(expected, LocalOcrService.NormalizeLanguageTag(input));
    }

    [Theory]
    [InlineData(new[] { "en-US", "ru" }, LocalOcrService.RuEnTag)]
    [InlineData(new[] { "ru-RU" }, LocalOcrService.RuEnTag)]
    [InlineData(new[] { "en-US", "ja-JP" }, LocalOcrService.CjkTag)]
    [InlineData(new[] { "zh-Hans-CN", "en-US" }, LocalOcrService.CjkTag)]
    [InlineData(new[] { "en-US", "ko-KR" }, LocalOcrService.KoreanTag)]
    [InlineData(new[] { "en-US", "ar-SA", "ja-JP" }, LocalOcrService.CjkTag)]
    [InlineData(new[] { "de-DE", "en-US" }, LocalOcrService.LatinTag)]
    [InlineData(new[] { "en-US" }, LocalOcrService.LatinTag)]
    [InlineData(new string[0], LocalOcrService.LatinTag)]
    public void ResolveAutoTag_picks_primary_non_english_script_or_latin_fallback(string[] preferred, string expected)
    {
        Assert.Equal(expected, LocalOcrService.ResolveAutoTag(preferred));
    }

    [Fact]
    public void EnsureModels_dicts_match_onnx_output_dimensions()
    {
        var paths = OcrModelStore.EnsureModels();
        Assert.True(File.Exists(paths.DetModelPath));
        Assert.True(File.Exists(paths.ClsModelPath));

        var recModels = new[]
        {
            (paths.CyrillicRecModelPath, paths.CyrillicDictPath),
            (paths.LatinRecModelPath, paths.LatinDictPath),
            (paths.CjkRecModelPath, paths.CjkDictPath),
            (paths.KoreanRecModelPath, paths.KoreanDictPath)
        };

        foreach (var (modelPath, dictPath) in recModels)
        {
            Assert.True(File.Exists(modelPath), $"Missing model: {modelPath}");
            Assert.True(File.Exists(dictPath), $"Missing dict: {dictPath}");

            var dictLines = File.ReadAllLines(dictPath);
            Assert.NotEmpty(dictLines);
            Assert.DoesNotContain(dictLines, line => line.Length == 0);

            using var session = new InferenceSession(modelPath);
            var output = session.OutputMetadata.Values.First();
            var classCount = output.Dimensions[2];
            // Index 0 = CTC blank ("#"), trailing entry = space (" ").
            Assert.Equal(classCount - 2, dictLines.Length);
        }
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
    public async Task RecognizeAsync_cyrillic_recognizes_mixed_russian_and_english_sample()
    {
        var samplePath = FindRepoSample(Path.Combine("tests", "assets", "ocr_ru.png"));
        var bitmap = new BitmapImage();
        bitmap.BeginInit();
        bitmap.CacheOption = BitmapCacheOption.OnLoad;
        bitmap.UriSource = new Uri(samplePath, UriKind.Absolute);
        bitmap.EndInit();
        bitmap.Freeze();

        using var ocr = new LocalOcrService();
        var outcome = await ocr.RecognizeAsync(bitmap, LocalOcrService.RuEnTag, CancellationToken.None);

        Assert.True(outcome.IsSuccess, outcome.ErrorMessage);
        Assert.Contains("Съешь же ещё этих мягких французских булок, да выпей чаю.", outcome.Text);
        Assert.Contains("В чащах юга жил бы цитрус? Да, но фальшивый экземпляр!", outcome.Text);
        Assert.Contains("Широкая электрификация южных губерний даст мощный толчок.", outcome.Text);
        Assert.Contains("The quick brown fox jumps over the lazy dog.", outcome.Text);
        Assert.Contains("Настройки сохранены. Проверьте подключение к сети.", outcome.Text);
        Assert.Contains("Съешь ещё булочек и выпей чаю с мёдом.", outcome.Text);
    }

    [Fact]
    public async Task RecognizeAsync_cyrillic_recognizes_dark_mode_bilingual_ui_text()
    {
        var darkBanner = RenderTextBitmap(
            "Сборка и тесты (66/66), Debug и Release запущены.",
            background: Color.FromRgb(18, 18, 22),
            foreground: Color.FromRgb(238, 240, 244),
            culture: "ru-RU",
            fontName: "Segoe UI",
            fontSize: 22);

        using var ocr = new LocalOcrService();
        var outcome = await ocr.RecognizeAsync(darkBanner, LocalOcrService.RuEnTag, CancellationToken.None);

        Assert.True(outcome.IsSuccess, outcome.ErrorMessage);
        Assert.Contains("Сборка и тесты", outcome.Text);
        Assert.Contains("(66/66)", outcome.Text);
        Assert.Contains("Debug", outcome.Text);
        Assert.Contains("Release", outcome.Text);
        Assert.Contains("запущены", outcome.Text);
    }

    [Theory]
    [InlineData("de-DE", "de-DE", "Überprüfung der Größe: Straße, Äpfel & Öl (100%).", new[] { "Überprüfung", "Größe", "Straße", "Äpfel", "Öl", "100%" })]
    [InlineData("fr-FR", "fr-FR", "Résumé: café crème, naïve et garçon à Paris.", new[] { "Résumé", "café", "crème", "naïve", "garçon", "Paris" })]
    [InlineData("es-ES", "es-ES", "¡Hola! ¿Dónde está el niño? Mañana será rápido.", new[] { "Hola", "Dónde", "está", "niño", "Mañana", "rápido" })]
    [InlineData("pt-BR", "pt-BR", "Configuração salva: ação, coração e não há erro.", new[] { "Configuração", "salva", "ação", "coração", "não", "erro" })]
    [InlineData("it-IT", "it-IT", "Città, perché, più caffè e velocità: è così!", new[] { "Città", "perché", "più", "caffè", "velocità", "così" })]
    [InlineData("pl-PL", "pl-PL", "Ustawienia zapisane: gęsi, wybór, środa, koń, ćma.", new[] { "Ustawienia", "zapisane", "gęsi", "wybór", "środa", "koń", "ćma" })]
    [InlineData("tr-TR", "tr-TR", "Güneşli güzel bir akşam: çağrı ve teşekkürler.", new[] { "Güneşli", "güzel", "akşam", "çağr", "teşekkürler" })]
    public async Task RecognizeAsync_latin_recognizes_european_diacritics(
        string languageTag, string culture, string text, string[] expectedTokens)
    {
        var bmp = RenderTextBitmap(
            text,
            background: Colors.White,
            foreground: Color.FromRgb(24, 24, 28),
            culture: culture,
            fontName: "Segoe UI",
            fontSize: 22);

        using var ocr = new LocalOcrService();
        var outcome = await ocr.RecognizeAsync(bmp, languageTag, CancellationToken.None);

        Assert.True(outcome.IsSuccess, outcome.ErrorMessage);
        foreach (var token in expectedTokens)
        {
            Assert.Contains(token, outcome.Text);
        }
    }

    [Fact]
    public async Task RecognizeAsync_cyrillic_recognizes_ukrainian_with_english()
    {
        var bmp = RenderTextBitmap(
            "Привіт, світе! Їжак, єнот і ґудзик — тест Snipglass.",
            background: Colors.White,
            foreground: Color.FromRgb(24, 24, 28),
            culture: "uk-UA",
            fontName: "Segoe UI",
            fontSize: 22);

        using var ocr = new LocalOcrService();
        var outcome = await ocr.RecognizeAsync(bmp, "uk-UA", CancellationToken.None);

        Assert.True(outcome.IsSuccess, outcome.ErrorMessage);
        Assert.Contains("Привіт", outcome.Text);
        Assert.Contains("світе", outcome.Text);
        Assert.Contains("Їжак", outcome.Text);
        Assert.Contains("єнот", outcome.Text);
        Assert.Contains("ґудзик", outcome.Text);
        Assert.Contains("тест", outcome.Text);
        Assert.Contains("Snipglass", outcome.Text);
    }

    [Theory]
    [InlineData("zh-CN", "zh-CN", "Microsoft YaHei", "欢迎使用 Snipglass 离线文字识别 2026", new[] { "欢迎使用", "Snipglass", "离线文字识别", "2026" })]
    [InlineData("zh-TW", "zh-TW", "Microsoft YaHei", "離線螢幕文字辨識工具", new[] { "離線", "文字", "工具" })]
    [InlineData("ja-JP", "ja-JP", "Yu Gothic", "画面のテキストをオフラインで認識します Snipglass", new[] { "画面", "テキスト", "オフライン", "認識", "Snipglass" })]
    public async Task RecognizeAsync_cjk_recognizes_chinese_and_japanese_with_english(
        string languageTag, string culture, string fontName, string text, string[] expectedTokens)
    {
        var bmp = RenderTextBitmap(
            text,
            background: Colors.White,
            foreground: Color.FromRgb(24, 24, 28),
            culture: culture,
            fontName: fontName,
            fontSize: 24);

        using var ocr = new LocalOcrService();
        var outcome = await ocr.RecognizeAsync(bmp, languageTag, CancellationToken.None);

        Assert.True(outcome.IsSuccess, outcome.ErrorMessage);
        foreach (var token in expectedTokens)
        {
            Assert.Contains(token, outcome.Text);
        }
    }

    [Fact]
    public async Task RecognizeAsync_korean_recognizes_hangul_with_english()
    {
        var bmp = RenderTextBitmap(
            "화면의 텍스트를 오프라인으로 인식합니다 Snipglass",
            background: Colors.White,
            foreground: Color.FromRgb(24, 24, 28),
            culture: "ko-KR",
            fontName: "Malgun Gothic",
            fontSize: 24);

        using var ocr = new LocalOcrService();
        var outcome = await ocr.RecognizeAsync(bmp, "ko-KR", CancellationToken.None);

        Assert.True(outcome.IsSuccess, outcome.ErrorMessage);
        Assert.Contains("화면의", outcome.Text);
        Assert.Contains("텍스트를", outcome.Text);
        Assert.Contains("오프라인으로", outcome.Text);
        Assert.Contains("인식합니다", outcome.Text);
        Assert.Contains("Snipglass", outcome.Text);
    }

    [Fact]
    public async Task RecognizeAsync_recognizes_dark_mode_cjk_and_korean_ui_text()
    {
        var jaBmp = RenderTextBitmap(
            "設定を保存しました · Dark Mode 100%",
            background: Color.FromRgb(18, 18, 22),
            foreground: Color.FromRgb(238, 240, 244),
            culture: "ja-JP",
            fontName: "Yu Gothic",
            fontSize: 24);

        var koBmp = RenderTextBitmap(
            "설정이 저장되었습니다 · Dark Mode 100%",
            background: Color.FromRgb(18, 18, 22),
            foreground: Color.FromRgb(238, 240, 244),
            culture: "ko-KR",
            fontName: "Malgun Gothic",
            fontSize: 24);

        using var ocr = new LocalOcrService();
        var jaOutcome = await ocr.RecognizeAsync(jaBmp, LocalOcrService.CjkTag, CancellationToken.None);
        var koOutcome = await ocr.RecognizeAsync(koBmp, LocalOcrService.KoreanTag, CancellationToken.None);

        Assert.True(jaOutcome.IsSuccess, jaOutcome.ErrorMessage);
        Assert.Contains("設定", jaOutcome.Text);
        Assert.Contains("保存", jaOutcome.Text);
        Assert.Contains("Dark Mode", jaOutcome.Text);

        Assert.True(koOutcome.IsSuccess, koOutcome.ErrorMessage);
        Assert.Contains("설정이", koOutcome.Text);
        Assert.Contains("저장되었습니다", koOutcome.Text);
        Assert.Contains("Dark Mode", koOutcome.Text);
    }

    [Fact]
    public async Task RecognizeAsync_cycles_across_all_four_engines_with_lru_eviction()
    {
        var ruBmp = RenderTextBitmap("Привет, мир!", Colors.White, Colors.Black, "ru-RU", "Segoe UI", 22);
        var latBmp = RenderTextBitmap("Über Straße café", Colors.White, Colors.Black, "de-DE", "Segoe UI", 22);
        var cjkBmp = RenderTextBitmap("离线文字识别", Colors.White, Colors.Black, "zh-CN", "Microsoft YaHei", 24);
        var koBmp = RenderTextBitmap("오프라인 인식", Colors.White, Colors.Black, "ko-KR", "Malgun Gothic", 24);

        using var ocr = new LocalOcrService();

        var r1 = await ocr.RecognizeAsync(ruBmp, LocalOcrService.RuEnTag, CancellationToken.None);
        var r2 = await ocr.RecognizeAsync(latBmp, LocalOcrService.LatinTag, CancellationToken.None);
        var r3 = await ocr.RecognizeAsync(cjkBmp, LocalOcrService.CjkTag, CancellationToken.None);
        var r4 = await ocr.RecognizeAsync(koBmp, LocalOcrService.KoreanTag, CancellationToken.None);
        // Evicted RuEn must reload cleanly when revisited.
        var r5 = await ocr.RecognizeAsync(ruBmp, LocalOcrService.RuEnTag, CancellationToken.None);

        Assert.True(r1.IsSuccess && r1.Text.Contains("Привет"));
        Assert.True(r2.IsSuccess && r2.Text.Contains("Straße"));
        Assert.True(r3.IsSuccess && r3.Text.Contains("离线"));
        Assert.True(r4.IsSuccess && r4.Text.Contains("오프라인"));
        Assert.True(r5.IsSuccess && r5.Text.Contains("Привет"));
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

    private static BitmapSource RenderTextBitmap(string text, Color background, Color foreground,
        string culture = "ru-RU", string fontName = "Segoe UI", double fontSize = 22)
    {
        BitmapSource? result = null;
        var thread = new Thread(() =>
        {
            var formatted = new FormattedText(
                text,
                CultureInfo.GetCultureInfo(culture),
                FlowDirection.LeftToRight,
                new Typeface(new FontFamily(fontName), FontStyles.Normal, FontWeights.Normal, FontStretches.Normal),
                fontSize,
                new SolidColorBrush(foreground),
                1.25);

            var width = (int)Math.Ceiling(formatted.Width) + 64;
            var height = (int)Math.Ceiling(formatted.Height) + 44;

            var visual = new DrawingVisual();
            using (var dc = visual.RenderOpen())
            {
                dc.DrawRectangle(new SolidColorBrush(background), null, new Rect(0, 0, width, height));
                dc.DrawText(formatted, new Point(32, 22));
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
