using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using Snipglass.Interop;

namespace Snipglass.Services;

/// <summary>
/// Live blur of whatever is behind a transparent window (Windows 10 and 11),
/// clipped to a rounded rectangle. Uses DWM BlurBehind consistently so resting
/// and dragging look identical without square Acrylic corner artifacts.
/// </summary>
internal static class WindowBlur
{
    public static bool TryEnable(Window window)
    {
        try
        {
            EnsureTransparentSurface(window);
            var handle = new WindowInteropHelper(window).EnsureHandle();

            var accent = new NativeMethods.AccentPolicy
            {
                AccentState = NativeMethods.ACCENT_ENABLE_BLURBEHIND
            };

            var size = Marshal.SizeOf<NativeMethods.AccentPolicy>();
            var pointer = Marshal.AllocHGlobal(size);
            try
            {
                Marshal.StructureToPtr(accent, pointer, false);
                var data = new NativeMethods.WindowCompositionAttributeData
                {
                    Attribute = NativeMethods.WCA_ACCENT_POLICY,
                    Data = pointer,
                    SizeOfData = size
                };
                return NativeMethods.SetWindowCompositionAttribute(handle, ref data) != 0;
            }
            finally
            {
                Marshal.FreeHGlobal(pointer);
            }
        }
        catch (Exception ex) when (ex is EntryPointNotFoundException or DllNotFoundException)
        {
            return false;
        }
    }

    /// <summary>
    /// Ensures a layered transparent window keeps both a transparent WPF Background and a
    /// transparent HwndTarget CompositionTarget.BackgroundColor (otherwise opaque white bleeds through).
    /// </summary>
    public static void EnsureTransparentSurface(Window window)
    {
        if (!window.AllowsTransparency)
        {
            return;
        }

        if (!ReferenceEquals(window.Background, Brushes.Transparent))
        {
            window.Background = Brushes.Transparent;
        }

        var handle = new WindowInteropHelper(window).Handle;
        if (handle != IntPtr.Zero && HwndSource.FromHwnd(handle)?.CompositionTarget is { } target)
        {
            if (target.BackgroundColor != Colors.Transparent)
            {
                target.BackgroundColor = Colors.Transparent;
            }
        }
    }

    public static void ApplyRoundedRegion(Window window, double cornerRadius)
    {
        var handle = new WindowInteropHelper(window).Handle;
        if (handle == IntPtr.Zero || window.ActualWidth <= 0 || window.ActualHeight <= 0)
        {
            return;
        }

        var dpi = VisualTreeHelper.GetDpi(window);
        int width;
        int height;
        if (NativeMethods.GetWindowRect(handle, out var rect) && rect.Width > 0 && rect.Height > 0)
        {
            width = rect.Width;
            height = rect.Height;
        }
        else
        {
            width = (int)Math.Ceiling(window.ActualWidth * dpi.DpiScaleX);
            height = (int)Math.Ceiling(window.ActualHeight * dpi.DpiScaleY);
        }

        var diameterX = (int)Math.Round(cornerRadius * 2 * dpi.DpiScaleX);
        var diameterY = (int)Math.Round(cornerRadius * 2 * dpi.DpiScaleY);

        var region = NativeMethods.CreateRoundRectRgn(0, 0, width + 1, height + 1, diameterX, diameterY);
        if (region != IntPtr.Zero)
        {
            // The system owns the region after a successful call.
            if (NativeMethods.SetWindowRgn(handle, region, true) == 0)
            {
                NativeMethods.DeleteObject(region);
            }
        }
    }
}
