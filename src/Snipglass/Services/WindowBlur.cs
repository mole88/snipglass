using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using Snipglass.Interop;

namespace Snipglass.Services;

/// <summary>
/// Live blur of whatever is behind a transparent window (Windows 10 and 11),
/// clipped to a rounded rectangle. Uses the deeper Acrylic blur (~30px Gaussian) on Windows 10 1803+
/// while resting, and drops to lightweight BlurBehind while dragging to avoid Win10 Acrylic drag lag.
/// </summary>
internal static class WindowBlur
{
    private static readonly bool SupportsAcrylic = Environment.OSVersion.Version.Build >= 17134;

    public static bool TryEnable(Window window, bool dragging = false)
    {
        try
        {
            EnsureTransparentSurface(window);
            var handle = new WindowInteropHelper(window).EnsureHandle();

            var useAcrylic = !dragging && SupportsAcrylic;
            var accent = useAcrylic
                ? new NativeMethods.AccentPolicy
                {
                    AccentState = NativeMethods.ACCENT_ENABLE_ACRYLICBLURBEHIND,
                    AccentFlags = 2,
                    // Minimal non-zero alpha (1/255) activates Windows 10's deep Gaussian Acrylic blur
                    // without tinting it, so WPF's WindowTint layer owns the exact theme color and slider alpha.
                    GradientColor = 0x01808080
                }
                : new NativeMethods.AccentPolicy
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
        var width = (int)Math.Ceiling(window.ActualWidth * dpi.DpiScaleX);
        var height = (int)Math.Ceiling(window.ActualHeight * dpi.DpiScaleY);
        var diameter = (int)Math.Round(cornerRadius * 2 * dpi.DpiScaleX);

        var region = NativeMethods.CreateRoundRectRgn(0, 0, width + 1, height + 1, diameter, diameter);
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
