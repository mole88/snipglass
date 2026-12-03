using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using TextSnap.Interop;
using TextSnap.Models;
using TextSnap.Services;

namespace TextSnap.Views;

public partial class ToastWindow : Window
{
    private const int DurationMs = 1500;

    public ToastWindow(string message)
    {
        InitializeComponent();
        MessageText.Text = message;
        Loaded += OnLoaded;
    }

    public static void Show(Int32Rect selection, Int32Rect workArea, string message)
    {
        var toast = new ToastWindow(message);
        toast.Show();
        toast.PlaceNear(selection, workArea);
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(DurationMs) };
        timer.Tick += (_, _) =>
        {
            timer.Stop();
            Close();
        };
        timer.Start();
    }

    private void PlaceNear(Int32Rect selection, Int32Rect workArea)
    {
        UpdateLayout();
        var handle = new WindowInteropHelper(this).Handle;
        if (handle == IntPtr.Zero)
        {
            return;
        }

        var dpi = VisualTreeHelper.GetDpi(this);
        var w = (int)Math.Ceiling(ActualWidth * dpi.DpiScaleX);
        var h = (int)Math.Ceiling(ActualHeight * dpi.DpiScaleY);

        var x = Math.Max(workArea.X, Math.Min(selection.X, workArea.X + workArea.Width - w));
        var below = selection.Y + selection.Height + 8;
        var y = below + h <= workArea.Y + workArea.Height
            ? below
            : Math.Max(workArea.Y, selection.Y - 8 - h);

        NativeMethods.SetWindowPos(handle, NativeMethods.HWND_TOPMOST, x, y, 0, 0,
            NativeMethods.SWP_NOSIZE | NativeMethods.SWP_NOACTIVATE | NativeMethods.SWP_SHOWWINDOW);
    }
}
