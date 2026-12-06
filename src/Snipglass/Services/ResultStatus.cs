using System.Globalization;
using Snipglass.Resources;

namespace Snipglass.Services;

public static class ResultStatus
{
    public static string Build(int lineCount, int charCount) =>
        $"{lineCount} {Plural(lineCount, Strings.LinesWordOne, Strings.LinesWordFew, Strings.LinesWordMany)} · " +
        $"{charCount} {Plural(charCount, Strings.CharsWordOne, Strings.CharsWordFew, Strings.CharsWordMany)}";

    public static string Plural(int count, string one, string few, string many, CultureInfo? culture = null)
    {
        var abs = Math.Abs(count);
        var lang = (culture ?? Strings.Culture ?? CultureInfo.CurrentUICulture).TwoLetterISOLanguageName;
        if (lang == "fr")
        {
            return abs <= 1 ? one : many;
        }

        if (lang is not ("ru" or "uk" or "be" or "sr" or "hr" or "bs"))
        {
            return abs == 1 ? one : many;
        }

        // Slavic plural rules: 1 / 2-4 / rest, with the 11-14 exception.
        var mod100 = abs % 100;
        var mod10 = abs % 10;

        if (mod100 is >= 11 and <= 14)
        {
            return many;
        }

        return mod10 switch
        {
            1 => one,
            >= 2 and <= 4 => few,
            _ => many
        };
    }
}
