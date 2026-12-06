using System.Windows;

namespace Snipglass.Models;

public readonly record struct BadgePlacement(double Left, double Top);

public static class BadgeLayout
{
    public const double Offset = 4;

    // Places the badge at the bottom-right corner of the selection, flipping above and
    // clamping so it always stays inside the monitor's client area.
    public static BadgePlacement Place(Rect selection, Size badge, Size available, double offset = Offset)
    {
        var left = selection.Right - badge.Width;
        var top = selection.Bottom + offset;

        if (top + badge.Height > available.Height)
        {
            top = selection.Bottom - badge.Height - offset;
        }

        left = Math.Max(0, Math.Min(left, available.Width - badge.Width));
        top = Math.Max(0, Math.Min(top, Math.Max(0, available.Height - badge.Height)));
        return new BadgePlacement(left, top);
    }
}
