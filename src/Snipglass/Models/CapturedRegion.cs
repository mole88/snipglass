using System.Windows;
using System.Windows.Media.Imaging;

namespace Snipglass.Models;

public sealed record CapturedRegion(
    MonitorInfo Monitor,
    Int32Rect LocalRect,
    BitmapSource Snapshot,
    BitmapSource Fragment)
{
    public Int32Rect GlobalRect => new(
        Monitor.Bounds.X + LocalRect.X,
        Monitor.Bounds.Y + LocalRect.Y,
        LocalRect.Width,
        LocalRect.Height);
}
