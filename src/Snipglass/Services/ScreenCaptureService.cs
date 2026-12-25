using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media.Imaging;
using Snipglass.Interop;
using Snipglass.Models;

namespace Snipglass.Services;

public sealed class ScreenCaptureService : IDisposable
{
    private IntPtr _screenDc;

    public IReadOnlyList<MonitorInfo> GetMonitors()
    {
        var monitors = new List<MonitorInfo>();
        NativeMethods.EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, (IntPtr hMonitor, IntPtr _, ref NativeMethods.RECT _, IntPtr _) =>
        {
            var info = new NativeMethods.MONITORINFOEX { cbSize = Marshal.SizeOf<NativeMethods.MONITORINFOEX>() };
            if (!NativeMethods.GetMonitorInfo(hMonitor, ref info))
            {
                return true;
            }

            uint dpiX = 96, dpiY = 96;
            if (NativeMethods.GetDpiForMonitor(hMonitor, NativeMethods.MDT_EFFECTIVE_DPI, out var x, out var y) == 0)
            {
                dpiX = x;
                dpiY = y;
            }

            monitors.Add(new MonitorInfo(
                hMonitor,
                info.szDevice,
                new Int32Rect(info.rcMonitor.Left, info.rcMonitor.Top, info.rcMonitor.Width, info.rcMonitor.Height),
                new Int32Rect(info.rcWork.Left, info.rcWork.Top, info.rcWork.Width, info.rcWork.Height),
                dpiX,
                dpiY));
            return true;
        }, IntPtr.Zero);

        return monitors;
    }

    public BitmapSource CaptureMonitor(MonitorInfo monitor) => CaptureBounds(monitor.Bounds);

    internal BitmapSource CaptureBounds(Int32Rect bounds)
    {
        var hScreen = GetScreenDc();
        var hMemory = NativeMethods.CreateCompatibleDC(hScreen);
        if (hMemory == IntPtr.Zero)
        {
            throw new Win32Exception(Marshal.GetLastWin32Error(), "CreateCompatibleDC failed.");
        }

        var hBitmap = NativeMethods.CreateCompatibleBitmap(hScreen, bounds.Width, bounds.Height);
        if (hBitmap == IntPtr.Zero)
        {
            NativeMethods.DeleteDC(hMemory);
            throw new Win32Exception(Marshal.GetLastWin32Error(), "CreateCompatibleBitmap failed.");
        }

        var hOld = NativeMethods.SelectObject(hMemory, hBitmap);
        try
        {
            if (!NativeMethods.BitBlt(hMemory, 0, 0, bounds.Width, bounds.Height, hScreen,
                    bounds.X, bounds.Y, NativeMethods.SRCCOPY | NativeMethods.CAPTUREBLT))
            {
                throw new Win32Exception(Marshal.GetLastWin32Error(), "BitBlt failed.");
            }

            var source = Imaging.CreateBitmapSourceFromHBitmap(
                hBitmap, IntPtr.Zero, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
            source.Freeze();
            return source;
        }
        finally
        {
            NativeMethods.SelectObject(hMemory, hOld);
            NativeMethods.DeleteObject(hBitmap);
            NativeMethods.DeleteDC(hMemory);
        }
    }

    public static BitmapSource Crop(BitmapSource source, Int32Rect rect)
    {
        var cropped = new CroppedBitmap(source, rect);
        cropped.Freeze();
        return cropped;
    }

    private IntPtr GetScreenDc()
    {
        if (_screenDc == IntPtr.Zero)
        {
            _screenDc = NativeMethods.GetDC(IntPtr.Zero);
            if (_screenDc == IntPtr.Zero)
            {
                throw new Win32Exception(Marshal.GetLastWin32Error(), "GetDC failed.");
            }
        }

        return _screenDc;
    }

    public void Dispose()
    {
        if (_screenDc != IntPtr.Zero)
        {
            NativeMethods.ReleaseDC(IntPtr.Zero, _screenDc);
            _screenDc = IntPtr.Zero;
        }
    }
}
