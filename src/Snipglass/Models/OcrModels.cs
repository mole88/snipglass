using System.Windows;

namespace Snipglass.Models;

public sealed record OcrWord(string Text, Rect Bounds);

public sealed record OcrLine(string Text, IReadOnlyList<OcrWord> Words)
{
    public double Top => Words.Count == 0 ? 0 : Words.Min(w => w.Bounds.Top);
    public double Bottom => Words.Count == 0 ? 0 : Words.Max(w => w.Bounds.Bottom);
    public double Height => Bottom - Top;
}
