using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using Snipglass.Resources;
using Snipglass.Services;

namespace Snipglass.Tests;

[Collection("Localization")]
public class LocalizationTests
{
    public static IEnumerable<object[]> AllUiLanguageTags() =>
        LocalizationService.SupportedLanguages.Select(l => new object[] { l.Tag });

    [Fact]
    public void All_resource_files_have_identical_keys_non_empty_values_and_matching_placeholders()
    {
        var neutral = ReadResx(FindRepoFile(Path.Combine("src", "Snipglass", "Resources", "Strings.resx")));
        Assert.NotEmpty(neutral);

        foreach (var option in LocalizationService.SupportedLanguages.Where(l => l.Tag != "en"))
        {
            var path = FindRepoFile(Path.Combine("src", "Snipglass", "Resources", $"Strings.{option.Tag}.resx"));
            var localized = ReadResx(path);

            Assert.Equal(
                neutral.Keys.OrderBy(k => k, StringComparer.Ordinal),
                localized.Keys.OrderBy(k => k, StringComparer.Ordinal));

            foreach (var (key, neutralValue) in neutral)
            {
                var expectedPlaceholders = Regex.Matches(neutralValue, @"\{\d+\}").Select(m => m.Value).OrderBy(x => x).ToList();
                var actualPlaceholders = Regex.Matches(localized[key], @"\{\d+\}").Select(m => m.Value).OrderBy(x => x).ToList();
                Assert.Equal(expectedPlaceholders, actualPlaceholders);
            }
        }
    }

    [Theory]
    [InlineData(null, null)]
    [InlineData("", null)]
    [InlineData("   ", null)]
    [InlineData("auto", null)]
    [InlineData("AUTO", null)]
    [InlineData("sv", null)]
    [InlineData("ar", null)]
    [InlineData("en", "en")]
    [InlineData("EN", "en")]
    [InlineData(" en-US ", "en")]
    [InlineData("ru", "ru")]
    [InlineData("RU-ru", "ru")]
    [InlineData("de", "de")]
    [InlineData("de-DE", "de")]
    [InlineData("es", "es")]
    [InlineData("es-MX", "es")]
    [InlineData("fr", "fr")]
    [InlineData("fr-CA", "fr")]
    [InlineData("pt", "pt")]
    [InlineData("pt-BR", "pt")]
    [InlineData("zh", "zh-Hans")]
    [InlineData("zh-CN", "zh-Hans")]
    [InlineData("zh-SG", "zh-Hans")]
    [InlineData("zh-Hans", "zh-Hans")]
    [InlineData("zh-Hans-CN", "zh-Hans")]
    [InlineData("zh_CN", "zh-Hans")]
    [InlineData("ja", "ja")]
    [InlineData("ja-JP", "ja")]
    [InlineData("ko", "ko")]
    [InlineData("ko-KR", "ko")]
    public void NormalizeTag_maps_supported_tags(string? input, string? expected)
    {
        Assert.Equal(expected, LocalizationService.NormalizeTag(input));
    }

    [Theory]
    [InlineData(new string[0], null)]
    [InlineData(new[] { "--lang", "en" }, "en")]
    [InlineData(new[] { "--lang", "ru" }, "ru")]
    [InlineData(new[] { "--LANG", "DE" }, "de")]
    [InlineData(new[] { "--lang=es" }, "es")]
    [InlineData(new[] { "--lang=fr-FR" }, "fr")]
    [InlineData(new[] { "--lang=pt-BR" }, "pt")]
    [InlineData(new[] { "--lang", "zh-CN" }, "zh-Hans")]
    [InlineData(new[] { "--lang=ja" }, "ja")]
    [InlineData(new[] { "--other", "--lang=ko" }, "ko")]
    [InlineData(new[] { "--lang", "auto" }, null)]
    [InlineData(new[] { "--lang=auto" }, null)]
    [InlineData(new[] { "--lang", "sv" }, null)]
    [InlineData(new[] { "--lang" }, null)]
    public void ParseCliOverride_handles_supported_forms(string[] args, string? expected)
    {
        Assert.Equal(expected, LocalizationService.ParseCliOverride(args));
    }

    [Theory]
    [MemberData(nameof(AllUiLanguageTags))]
    public void Apply_loads_localized_strings_for_every_supported_language(string tag)
    {
        var prevStringsCulture = Strings.Culture;
        var prevThreadCulture = Thread.CurrentThread.CurrentUICulture;
        var prevDefaultCulture = CultureInfo.DefaultThreadCurrentUICulture;

        try
        {
            LocalizationService.Apply(tag);
            Assert.False(string.IsNullOrWhiteSpace(Strings.Settings_Title));
            Assert.False(string.IsNullOrWhiteSpace(Strings.Menu_Capture));
            Assert.False(string.IsNullOrWhiteSpace(Strings.Settings_UiLanguage));
            Assert.False(string.IsNullOrWhiteSpace(Strings.Ocr_Failed));
            Assert.Contains("1.2.3", Strings.MenuUpdateReady("1.2.3"));
            Assert.Contains("Win+Shift+Q", Strings.HotkeyBusyNotification("Win+Shift+Q"));
            Assert.Contains("ja-JP", Strings.OcrLanguageNotInstalled("ja-JP"));
            Assert.Contains(Strings.Ocr_LangLatin, Strings.AutoLanguageFull(Strings.Ocr_LangLatin));

            if (tag != "en")
            {
                Assert.NotEqual("Could not recognize text.", Strings.Ocr_Failed);
            }
        }
        finally
        {
            Strings.Culture = prevStringsCulture;
            Thread.CurrentThread.CurrentUICulture = prevThreadCulture;
            CultureInfo.DefaultThreadCurrentUICulture = prevDefaultCulture;
        }
    }

    [Fact]
    public void Apply_and_Strings_resolve_english_russian_and_fallback()
    {
        var prevStringsCulture = Strings.Culture;
        var prevThreadCulture = Thread.CurrentThread.CurrentUICulture;
        var prevDefaultCulture = CultureInfo.DefaultThreadCurrentUICulture;

        try
        {
            LocalizationService.Apply("en");
            Assert.Equal("Settings", Strings.Settings_Title);
            Assert.Equal("Capture text", Strings.Menu_Capture);
            Assert.Equal("Interface", Strings.Settings_UiLanguage);
            Assert.Equal("Could not recognize text.", Strings.Ocr_Failed);
            Assert.Equal("Restart to update (v1.2.3)", Strings.MenuUpdateReady("1.2.3"));
            Assert.Equal("Shortcut Win+Shift+Q is already used by another app.",
                Strings.HotkeyBusyNotification("Win+Shift+Q"));
            Assert.Equal("OCR language ja-JP is not installed.", Strings.OcrLanguageNotInstalled("ja-JP"));

            LocalizationService.Apply("ru");
            Assert.Equal("Настройки", Strings.Settings_Title);
            Assert.Equal("Распознать область", Strings.Menu_Capture);
            Assert.Equal("Интерфейс", Strings.Settings_UiLanguage);
            Assert.Equal("Не удалось распознать текст.", Strings.Ocr_Failed);
            Assert.Equal("Обновить до v1.2.3…", Strings.MenuUpdateReady("1.2.3"));
            Assert.Equal("Сочетание Win+Shift+Q занято другой программой.",
                Strings.HotkeyBusyNotification("Win+Shift+Q"));
            Assert.Equal("Не установлен язык распознавания ja-JP.", Strings.OcrLanguageNotInstalled("ja-JP"));

            // Unsupported culture falls back to neutral English Strings.resx.
            var swedish = CultureInfo.GetCultureInfo("sv");
            Thread.CurrentThread.CurrentUICulture = swedish;
            Strings.Culture = swedish;
            Assert.Equal("Settings", Strings.Settings_Title);
            Assert.Equal("Capture text", Strings.Menu_Capture);
        }
        finally
        {
            Strings.Culture = prevStringsCulture;
            Thread.CurrentThread.CurrentUICulture = prevThreadCulture;
            CultureInfo.DefaultThreadCurrentUICulture = prevDefaultCulture;
        }
    }

    private static Dictionary<string, string> ReadResx(string path)
    {
        var doc = XDocument.Load(path);
        var entries = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var element in doc.Root?.Elements("data") ?? [])
        {
            var name = element.Attribute("name")?.Value;
            var value = element.Element("value")?.Value;
            Assert.False(string.IsNullOrWhiteSpace(name), $"Empty resource key in {path}");
            Assert.False(string.IsNullOrWhiteSpace(value), $"Empty resource value for '{name}' in {path}");
            Assert.True(entries.TryAdd(name!, value!), $"Duplicate resource key '{name}' in {path}");
        }

        return entries;
    }

    private static string FindRepoFile(string relativePath)
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            var candidate = Path.Combine(dir.FullName, relativePath);
            if (File.Exists(candidate))
            {
                return candidate;
            }

            dir = dir.Parent;
        }

        throw new FileNotFoundException($"File '{relativePath}' not found from {AppContext.BaseDirectory}");
    }
}
