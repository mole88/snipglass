using System.Globalization;
using System.IO;
using System.Xml.Linq;
using Snipglass.Resources;
using Snipglass.Services;

namespace Snipglass.Tests;

[Collection("Localization")]
public class LocalizationTests
{
    [Fact]
    public void Resource_files_have_identical_keys_and_non_empty_values()
    {
        var neutral = ReadResx(FindRepoFile(Path.Combine("src", "Snipglass", "Resources", "Strings.resx")));
        var russian = ReadResx(FindRepoFile(Path.Combine("src", "Snipglass", "Resources", "Strings.ru.resx")));

        Assert.NotEmpty(neutral);
        Assert.Equal(
            neutral.Keys.OrderBy(k => k, StringComparer.Ordinal),
            russian.Keys.OrderBy(k => k, StringComparer.Ordinal));
    }

    [Theory]
    [InlineData(null, null)]
    [InlineData("", null)]
    [InlineData("   ", null)]
    [InlineData("auto", null)]
    [InlineData("AUTO", null)]
    [InlineData("de", null)]
    [InlineData("en", "en")]
    [InlineData("EN", "en")]
    [InlineData(" en ", "en")]
    [InlineData("ru", "ru")]
    [InlineData("RU", "ru")]
    public void NormalizeTag_maps_supported_tags(string? input, string? expected)
    {
        Assert.Equal(expected, LocalizationService.NormalizeTag(input));
    }

    [Theory]
    [InlineData(new string[0], null)]
    [InlineData(new[] { "--lang", "en" }, "en")]
    [InlineData(new[] { "--lang", "ru" }, "ru")]
    [InlineData(new[] { "--LANG", "EN" }, "en")]
    [InlineData(new[] { "--lang=en" }, "en")]
    [InlineData(new[] { "--lang=RU" }, "ru")]
    [InlineData(new[] { "--other", "--lang=ru" }, "ru")]
    [InlineData(new[] { "--lang", "auto" }, null)]
    [InlineData(new[] { "--lang=auto" }, null)]
    [InlineData(new[] { "--lang", "fr" }, null)]
    [InlineData(new[] { "--lang" }, null)]
    public void ParseCliOverride_handles_supported_forms(string[] args, string? expected)
    {
        Assert.Equal(expected, LocalizationService.ParseCliOverride(args));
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

            // Non-Russian unsupported culture falls back to neutral English Strings.resx.
            var german = CultureInfo.GetCultureInfo("de");
            Thread.CurrentThread.CurrentUICulture = german;
            Strings.Culture = german;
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
