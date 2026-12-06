using System.Text;
using Snipglass.Models;

namespace Snipglass.Services;

public enum TextLayoutMode
{
    AsOnScreen,
    MergeLines
}

public static class TextFormatter
{
    // Gap, as a multiple of the median line height, above which a new paragraph begins.
    public const double ParagraphGapFactor = 0.75;

    public static string Format(IReadOnlyList<OcrLine> lines, TextLayoutMode mode) =>
        mode == TextLayoutMode.MergeLines ? MergeLines(lines) : AsOnScreen(lines);

    // F4.3: words joined by spaces, lines by CRLF, engine order preserved.
    public static string AsOnScreen(IReadOnlyList<OcrLine> lines)
    {
        var trimmed = lines.Select(l => l.Text.TrimEnd()).ToList();
        var start = 0;
        var end = trimmed.Count - 1;
        while (start <= end && trimmed[start].Length == 0)
        {
            start++;
        }

        while (end >= start && trimmed[end].Length == 0)
        {
            end--;
        }

        if (start > end)
        {
            return string.Empty;
        }

        return string.Join("\r\n", trimmed.Skip(start).Take(end - start + 1));
    }

    // F4.4: group lines into paragraphs by vertical gap, join by spaces,
    // heal hyphenation, separate paragraphs with CRLF.
    public static string MergeLines(IReadOnlyList<OcrLine> lines)
    {
        var ordered = lines
            .Where(l => !string.IsNullOrWhiteSpace(l.Text))
            .OrderBy(l => l.Top)
            .ThenBy(l => l.Words.Count == 0 ? 0 : l.Words.Min(w => w.Bounds.Left))
            .ToList();

        if (ordered.Count == 0)
        {
            return string.Empty;
        }

        var medianHeight = Median(ordered.Select(l => l.Height).Where(h => h > 0).ToList());
        var threshold = medianHeight * ParagraphGapFactor;

        var paragraphs = new List<List<OcrLine>>();
        var current = new List<OcrLine> { ordered[0] };
        paragraphs.Add(current);

        for (var i = 1; i < ordered.Count; i++)
        {
            var gap = ordered[i].Top - ordered[i - 1].Bottom;
            if (gap > threshold)
            {
                current = [ordered[i]];
                paragraphs.Add(current);
            }
            else
            {
                current.Add(ordered[i]);
            }
        }

        var builder = new StringBuilder();
        foreach (var paragraph in paragraphs)
        {
            if (builder.Length > 0)
            {
                builder.Append("\r\n");
            }

            builder.Append(JoinParagraph(paragraph));
        }

        return builder.ToString();
    }

    private static string JoinParagraph(IReadOnlyList<OcrLine> paragraph)
    {
        var builder = new StringBuilder();
        foreach (var line in paragraph)
        {
            var text = line.Text.Trim();
            if (text.Length == 0)
            {
                continue;
            }

            if (builder.Length == 0)
            {
                builder.Append(text);
                continue;
            }

            var previous = builder[^1];
            if (previous == '-' && StartsWithLowercase(text))
            {
                builder.Length--;
                builder.Append(text);
            }
            else if (IsCjkNoSpaceChar(previous) && IsCjkNoSpaceChar(text[0]))
            {
                builder.Append(text);
            }
            else
            {
                builder.Append(' ');
                builder.Append(text);
            }
        }

        return builder.ToString();
    }

    internal static bool IsCjkNoSpaceChar(char c) => c is
        (>= '\u3000' and <= '\u303F') or // CJK Symbols and Punctuation
        (>= '\u3040' and <= '\u309F') or // Hiragana
        (>= '\u30A0' and <= '\u30FF') or // Katakana
        (>= '\u3400' and <= '\u4DBF') or // CJK Unified Ideographs Extension A
        (>= '\u4E00' and <= '\u9FFF') or // CJK Unified Ideographs
        (>= '\uF900' and <= '\uFAFF') or // CJK Compatibility Ideographs
        (>= '\uFF01' and <= '\uFF60') or // Fullwidth ASCII variants
        (>= '\uFFE0' and <= '\uFFE6');   // Fullwidth symbol variants

    private static bool StartsWithLowercase(string text) =>
        text.Length > 0 && char.IsLower(text[0]);

    private static double Median(IReadOnlyList<double> values)
    {
        if (values.Count == 0)
        {
            return 0;
        }

        var sorted = values.OrderBy(v => v).ToList();
        var mid = sorted.Count / 2;
        return sorted.Count % 2 == 1
            ? sorted[mid]
            : (sorted[mid - 1] + sorted[mid]) / 2.0;
    }
}
