using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using Snipglass.Interop;
using Snipglass.Services;
using Wpf.Ui.Controls;

namespace Snipglass.Views;

public enum ToastKind
{
    Success,
    Warning,
    Error
}

public partial class ToastWindow : Window
{
    private const int DurationMs = 2000;
    private const double ShadowMargin = 16;
    private const int Gap = 8;
    private static ToastWindow? _current;

    private readonly DispatcherTimer _timer;
    private bool _closing;

    public ToastWindow(string title, string? detail = null, ToastKind kind = ToastKind.Success,
        GlassBackdrop? backdrop = null)
    {
        InitializeComponent();

        TitleText.Text = title;
        if (!string.IsNullOrWhiteSpace(detail))
        {
            DetailText.Text = detail;
            DetailText.Visibility = Visibility.Visible;
        }

        Glass.Backdrop = backdrop;
        ApplyKind(kind);

        _timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(DurationMs) };
        _timer.Tick += (_, _) => Dismiss();

        SourceInitialized += OnSourceInitialized;
        Loaded += OnLoaded;
        Closed += (_, _) =>
        {
            _timer.Stop();
            if (ReferenceEquals(_current, this))
            {
                _current = null;
            }
        };
    }

    public static void Show(Int32Rect selection, Int32Rect workArea, string title,
        string? detail = null, ToastKind kind = ToastKind.Success, GlassBackdrop? backdrop = null)
    {
        _current?.CloseImmediate();

        var toast = new ToastWindow(title, detail, kind, backdrop);
        _current = toast;
        toast.Show();
        toast.PlaceNear(selection, workArea);
    }

    private void ApplyKind(ToastKind kind)
    {
        var (symbol, brushKey) = kind switch
        {
            ToastKind.Warning => (SymbolRegular.Warning20, "GlassWarningBrush"),
            ToastKind.Error => (SymbolRegular.ErrorCircle20, "GlassDangerBrush"),
            _ => (SymbolRegular.CheckmarkCircle20, "GlassSuccessBrush")
        };

        StatusIcon.Symbol = symbol;
        StatusIcon.SetResourceReference(ForegroundProperty, brushKey);
    }

    private void OnSourceInitialized(object? sender, EventArgs e)
    {
        var handle = new WindowInteropHelper(this).Handle;
        if (handle == IntPtr.Zero)
        {
            return;
        }

        var exStyle = NativeMethods.GetWindowLongPtr(handle, NativeMethods.GWL_EXSTYLE).ToInt64();
        NativeMethods.SetWindowLongPtr(handle, NativeMethods.GWL_EXSTYLE,
            new IntPtr(exStyle | NativeMethods.WS_EX_NOACTIVATE | NativeMethods.WS_EX_TOOLWINDOW));
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        if (SystemParameters.ClientAreaAnimation)
        {
            Opacity = 0;
            var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
            BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(160)) { EasingFunction = ease });

            var scale = new ScaleTransform(0.95, 0.95);
            RootGrid.RenderTransformOrigin = new Point(0.5, 0.5);
            RootGrid.RenderTransform = scale;
            var grow = new DoubleAnimation(0.95, 1, TimeSpan.FromMilliseconds(200)) { EasingFunction = ease };
            grow.Completed += (_, _) => Glass.RefreshBackdrop();
            scale.BeginAnimation(ScaleTransform.ScaleXProperty, grow);
            scale.BeginAnimation(ScaleTransform.ScaleYProperty, grow);
        }

        _timer.Start();
    }

    private void OnClicked(object sender, MouseButtonEventArgs e)
    {
        e.Handled = true;
        Dismiss();
    }

    private void Dismiss()
    {
        if (_closing)
        {
            return;
        }

        _closing = true;
        _timer.Stop();

        if (!SystemParameters.ClientAreaAnimation)
        {
            Close();
            return;
        }

        var fade = new DoubleAnimation(Opacity, 0, TimeSpan.FromMilliseconds(180));
        fade.Completed += (_, _) => Close();
        BeginAnimation(OpacityProperty, fade);
    }

    private void CloseImmediate()
    {
        if (_closing)
        {
            return;
        }

        _closing = true;
        _timer.Stop();
        Close();
    }

    private void PlaceNear(Int32Rect selection, Int32Rect workArea)
    {
        UpdateLayout();
        var handle = new WindowInteropHelper(this).Handle;
        if (handle == IntPtr.Zero)
        {
            return;
        }

        // Position the visible pill; the window itself is larger by the shadow margin.
        var dpi = VisualTreeHelper.GetDpi(this);
        var marginX = (int)Math.Round(ShadowMargin * dpi.DpiScaleX);
        var marginY = (int)Math.Round(ShadowMargin * dpi.DpiScaleY);
        var w = (int)Math.Ceiling(ActualWidth * dpi.DpiScaleX) - marginX * 2;
        var h = (int)Math.Ceiling(ActualHeight * dpi.DpiScaleY) - marginY * 2;

        var x = Math.Max(workArea.X, Math.Min(selection.X, workArea.X + workArea.Width - w));
        var below = selection.Y + selection.Height + Gap;
        var y = below + h <= workArea.Y + workArea.Height
            ? below
            : Math.Max(workArea.Y, selection.Y - Gap - h);

        NativeMethods.SetWindowPos(handle, NativeMethods.HWND_TOPMOST, x - marginX, y - marginY, 0, 0,
            NativeMethods.SWP_NOSIZE | NativeMethods.SWP_NOACTIVATE | NativeMethods.SWP_SHOWWINDOW);
        Glass.RefreshBackdrop();
    }
}
