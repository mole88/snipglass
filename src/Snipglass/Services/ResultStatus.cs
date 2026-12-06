using Snipglass.Resources;

namespace Snipglass.Services;

public static class ResultStatus
{
    public static string Build(int lineCount, int charCount) =>
        $"{lineCount} {Plural(lineCount, Strings.LinesWordOne, Strings.LinesWordFew, Strings.LinesWordMany)} · " +
        $"{charCount} {Plural(charCount, Strings.CharsWordOne, Strings.CharsWordFew, Strings.CharsWordMany)}";

    // Russian plural rules: 1 / 2-4 / rest, with the 11-14 exception.
    public static string Plural(int count, string one, string few, string many)
    {
        var mod100 = Math.Abs(count) % 100;
        var mod10 = Math.Abs(count) % 10;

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
