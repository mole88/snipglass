using System.Globalization;
using Snipglass.Resources;

namespace Snipglass.Services;

public sealed record UiLanguageOption(string Tag, string NativeName);

public static class LocalizationService
{
    private static readonly CultureInfo InitialSystemCulture = CultureInfo.CurrentUICulture;

    public static IReadOnlyList<UiLanguageOption> SupportedLanguages { get; } =
    [
        new("en", "English"),
        new("ru", "Русский"),
        new("de", "Deutsch"),
        new("es", "Español"),
        new("fr", "Français"),
        new("pt", "Português"),
        new("zh-Hans", "中文"),
        new("ja", "日本語"),
        new("ko", "한국어")
    ];

    public static string? NormalizeTag(string? tag)
    {
        if (string.IsNullOrWhiteSpace(tag))
        {
            return null;
        }

        var trimmed = tag.Trim().Replace('_', '-');
        if (trimmed.Equals("auto", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        if (StartsWithSubtag(trimmed, "zh"))
        {
            // All UI Chinese translations map to Simplified Chinese ("zh-Hans") unless we ship zh-Hant later.
            return "zh-Hans";
        }

        foreach (var option in SupportedLanguages)
        {
            if (StartsWithSubtag(trimmed, option.Tag))
            {
                return option.Tag;
            }
        }

        return null;
    }

    public static CultureInfo ResolveCulture(string? uiLanguage) =>
        NormalizeTag(uiLanguage) is { } normalized
            ? CultureInfo.GetCultureInfo(normalized)
            : InitialSystemCulture;

    public static void Apply(string? uiLanguage)
    {
        var culture = ResolveCulture(uiLanguage);
        CultureInfo.DefaultThreadCurrentUICulture = culture;
        Thread.CurrentThread.CurrentUICulture = culture;
        Strings.Culture = culture;
    }

    public static string? ParseCliOverride(string[] args)
    {
        if (args is null)
        {
            return null;
        }

        string? result = null;
        for (var i = 0; i < args.Length; i++)
        {
            var arg = args[i];
            if (arg.StartsWith("--lang=", StringComparison.OrdinalIgnoreCase))
            {
                result = NormalizeTag(arg["--lang=".Length..]);
            }
            else if (arg.Equals("--lang", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
            {
                result = NormalizeTag(args[++i]);
            }
        }

        return result;
    }

    private static bool StartsWithSubtag(string tag, string prefix) =>
        tag.Equals(prefix, StringComparison.OrdinalIgnoreCase) ||
        tag.StartsWith(prefix + "-", StringComparison.OrdinalIgnoreCase);
}
