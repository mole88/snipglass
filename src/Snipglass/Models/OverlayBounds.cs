using System.Windows;

namespace Snipglass.Models;

public static class OverlayBounds
{
    /// <summary>
    /// Window rectangle for a capture overlay: the monitor plus one extra pixel.
    /// </summary>
    /// <remarks>
    /// A topmost window that exactly covers a monitor is treated by Windows as fullscreen and its
    /// frames bypass normal composition. WPF then only gets its changed regions on screen, so the
    /// dim layer can be missing while the hint shows up as a stray rectangle. One extra pixel
    /// avoids that. It goes to the right or bottom (so content stays at the window origin),
    /// preferring a side with no neighbouring monitor.
    /// </remarks>
    public static Int32Rect Compute(Int32Rect monitor, IReadOnlyList<Int32Rect> allMonitors)
    {
        var bottomFree = !allMonitors.Any(m => !m.Equals(monitor) && TouchesBelow(monitor, m));
        if (bottomFree)
        {
            return new Int32Rect(monitor.X, monitor.Y, monitor.Width, monitor.Height + 1);
        }

        var rightFree = !allMonitors.Any(m => !m.Equals(monitor) && TouchesRight(monitor, m));
        return rightFree
            ? new Int32Rect(monitor.X, monitor.Y, monitor.Width + 1, monitor.Height)
            : new Int32Rect(monitor.X, monitor.Y, monitor.Width, monitor.Height + 1);
    }

    private static bool TouchesBelow(Int32Rect a, Int32Rect b) =>
        b.Y == a.Y + a.Height && b.X < a.X + a.Width && b.X + b.Width > a.X;

    private static bool TouchesRight(Int32Rect a, Int32Rect b) =>
        b.X == a.X + a.Width && b.Y < a.Y + a.Height && b.Y + b.Height > a.Y;
}
