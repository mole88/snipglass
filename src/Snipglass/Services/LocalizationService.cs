using System.Globalization;
using Snipglass.Resources;

namespace Snipglass.Services;

public static class LocalizationService
{
    private static readonly CultureInfo InitialSystemCulture = CultureInfo.CurrentUICulture;

    public static string? NormalizeTag(string? tag)
    {
        if (string.IsNullOrWhiteSpace(tag))
        {
            return null;
        }

        var trimmed = tag.Trim();
        if (trimmed.Equals("en", StringComparison.OrdinalIgnoreCase))
        {
            return "en";
        }

        if (trimmed.Equals("ru", StringComparison.OrdinalIgnoreCase))
        {
            return "ru";
        }

        return null;
    }

    public static CultureInfo ResolveCulture(string? uiLanguage) =>
        NormalizeTag(uiLanguage) switch
        {
            "en" => CultureInfo.GetCultureInfo("en"),
            "ru" => CultureInfo.GetCultureInfo("ru"),
            _ => InitialSystemCulture
        };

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
}
