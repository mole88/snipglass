using System.Runtime.InteropServices;
using System.Windows;

namespace Snipglass.Interop;

/// <summary>
/// A hidden 1:1 magnifier on the capture thread. Its exclusion list is local to
/// this control, so normal screenshots of the glass window still work.
/// </summary>
internal sealed class BackgroundCapture : IDisposable
{
    private const int WsExLayered = 0x80000;
    private const int WsPopup = unchecked((int)0x80000000);
    private const int WsVisibleChild = 0x50000000;
    private const int Exclude = 0;

    // All instances live on DesktopGlass's single worker dispatcher.
    private static int _instances;
    private readonly IntPtr _excluded;
    private readonly IntPtr[] _windows = new IntPtr[64];
    private readonly IntPtr[] _filtered = new IntPtr[64];
    private int _filterCount;
    private readonly ImageCallback _callback;
    private IntPtr _host;
    private IntPtr _magnifier;
    private int _width;
    private int _height;
    private int[]? _destination;
    private bool _received;

    public BackgroundCapture(IntPtr excluded)
    {
        _excluded = excluded;
        _callback = CopyFrame;
        if (_instances == 0 && !MagInitialize())
        {
            throw new InvalidOperationException("Magnification is unavailable.");
        }

        _instances++;
    }

    private bool CreateControl(Int32Rect area)
    {
        // Keep the host hidden but within a display. The source and control
        // must always have exactly the same physical size, including at high DPI.
        if (_host != IntPtr.Zero)
        {
            DestroyWindow(_host);
        }

        _width = area.Width;
        _height = area.Height;
        _host = CreateWindowEx(WsExLayered | NativeMethods.WS_EX_TOOLWINDOW | NativeMethods.WS_EX_NOACTIVATE,
            "Static", null, WsPopup, area.X, area.Y, _width, _height, 0, 0, 0, 0);
        if (_host == IntPtr.Zero)
        {
            return false;
        }

        _magnifier = CreateWindowEx(0, "Magnifier", null, WsVisibleChild, 0, 0, _width, _height, _host, 0, 0, 0);
        _filterCount = 0;
        return _magnifier != IntPtr.Zero && MagSetImageScalingCallback(_magnifier, _callback);
    }

    private bool ExcludeForeground()
    {
        // Only sample layers below this window. In particular, two overlapping
        // glass windows must not feed their rendered pixels back into one another.
        const int previous = 3; // GW_HWNDPREV
        _windows[0] = _excluded;
        var count = 1;
        var hwnd = _excluded;
        for (var i = 0; i < 256 && count < _windows.Length; i++)
        {
            hwnd = GetWindow(hwnd, previous);
            if (hwnd == IntPtr.Zero)
            {
                break;
            }

            if (IsWindowVisible(hwnd))
            {
                _windows[count++] = hwnd;
            }
        }

        if (_windows.AsSpan(0, count).SequenceEqual(_filtered.AsSpan(0, _filterCount)))
        {
            return true;
        }

        if (!MagSetWindowFilterList(_magnifier, Exclude, count, _windows))
        {
            return false;
        }

        Array.Copy(_windows, _filtered, count);
        _filterCount = count;
        return true;
    }

    public bool Read(Int32Rect area, int[] pixels)
    {
        if ((_width != area.Width || _height != area.Height) && !CreateControl(area))
        {
            return false;
        }

        // A monitor/DPI change must never turn this into a scaling request.
        if (!NativeMethods.GetWindowRect(_magnifier, out var actual) ||
            actual.Width != area.Width || actual.Height != area.Height || !ExcludeForeground())
        {
            return false;
        }

        var source = new NativeMethods.RECT
        {
            Left = area.X, Top = area.Y, Right = area.X + _width, Bottom = area.Y + _height
        };

        // This legacy callback is optional. Only accept a complete synchronous
        // frame. On unsupported systems the original textures remain usable.
        _destination = pixels;
        _received = false;
        var ok = MagSetWindowSource(_magnifier, source);
        _destination = null;
        return ok && _received;
    }

    private bool CopyFrame(IntPtr hwnd, IntPtr source, ImageHeader header, IntPtr dest, ImageHeader destHeader,
        NativeMethods.RECT unclipped, NativeMethods.RECT clipped, IntPtr dirty)
    {
        if (_destination is not { } pixels || source == IntPtr.Zero || header.Width != _width ||
            header.Height != _height || header.Stride != _width * 4 || header.Offset != 0 ||
            header.Size < (nuint)(_width * _height * 4) || pixels.Length != _width * _height)
        {
            return false;
        }

        Marshal.Copy(source, pixels, 0, pixels.Length);
        _received = true;
        return true;
    }

    public void Dispose()
    {
        if (_host != IntPtr.Zero)
        {
            DestroyWindow(_host);
        }

        GC.KeepAlive(_callback);
        if (--_instances == 0)
        {
            MagUninitialize();
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct ImageHeader
    {
        public int Width, Height;
        public Guid Format;
        public int Stride, Offset;
        public nuint Size;
    }

    private delegate bool ImageCallback(IntPtr hwnd, IntPtr source, ImageHeader header, IntPtr dest,
        ImageHeader destHeader, NativeMethods.RECT unclipped, NativeMethods.RECT clipped, IntPtr dirty);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr CreateWindowEx(int exStyle, string className, string? title, int style,
        int x, int y, int width, int height, IntPtr parent, IntPtr menu, IntPtr instance, IntPtr param);

    [DllImport("user32.dll")]
    private static extern bool DestroyWindow(IntPtr hwnd);

    [DllImport("user32.dll")]
    private static extern IntPtr GetWindow(IntPtr hwnd, int command);

    [DllImport("user32.dll")]
    private static extern bool IsWindowVisible(IntPtr hwnd);

    [DllImport("Magnification.dll")]
    private static extern bool MagInitialize();

    [DllImport("Magnification.dll")]
    private static extern bool MagUninitialize();

    [DllImport("Magnification.dll")]
    private static extern bool MagSetWindowSource(IntPtr hwnd, NativeMethods.RECT source);

    [DllImport("Magnification.dll")]
    private static extern bool MagSetWindowFilterList(IntPtr hwnd, int mode, int count, IntPtr[] excluded);

    [DllImport("Magnification.dll")]
    private static extern bool MagSetImageScalingCallback(IntPtr hwnd, ImageCallback callback);
}
