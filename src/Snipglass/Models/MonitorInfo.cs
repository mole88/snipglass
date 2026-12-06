using System.Windows;

namespace Snipglass.Models;

public sealed record MonitorInfo(
    IntPtr Handle,
    string DeviceName,
    Int32Rect Bounds,
    Int32Rect WorkArea,
    uint DpiX,
    uint DpiY)
{
    public double DpiScale => DpiX / 96.0;

    public bool Contains(int x, int y) =>
        x >= Bounds.X && x < Bounds.X + Bounds.Width && y >= Bounds.Y && y < Bounds.Y + Bounds.Height;
}
