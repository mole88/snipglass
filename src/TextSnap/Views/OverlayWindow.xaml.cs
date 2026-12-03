using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using TextSnap.Interop;
using TextSnap.Models;
using TextSnap.Resources;

namespace TextSnap.Views;

public partial class OverlayWindow : Window
{
    private const int MinSelectionSize = 6;
    private const double BadgeOffset = 4;

    private readonly MonitorInfo _monitor;
    private readonly DispatcherTimer _hintTimer;
    private Point? _startPhysical;
    private Point? _currentPhysical;
    private bool _dragging;
    private bool _finished;

    public OverlayWindow(MonitorInfo monitor, BitmapSource snapshot)
    {
        InitializeComponent();

        _monitor = monitor;
        SnapshotImage.Source = snapshot;
        HintText.Text = Strings.OverlayHint;

        _hintTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
        _hintTimer.Tick += (_, _) => HideHint();

        SourceInitialized += OnSourceInitialized;
        Loaded += OnLoaded;
        PreviewKeyDown += OnPreviewKeyDown;
        MouseLeftButtonDown += OnMouseLeftButtonDown;
        MouseMove += OnMouseMove;
        MouseLeftButtonUp += OnMouseLeftButtonUp;
        MouseRightButtonDown += (_, e) =>
        {
            e.Handled = true;
            Cancel();
        };
        Closed += (_, _) => _hintTimer.Stop();
    }

    public event EventHandler<Int32Rect>? SelectionCompleted;
    public event EventHandler? SelectionCancelled;

    public MonitorInfo Monitor => _monitor;

    public bool IsInputFinished { get; set; }

    private double DpiScaleX => VisualTreeHelper.GetDpi(this).DpiScaleX;
    private double DpiScaleY => VisualTreeHelper.GetDpi(this).DpiScaleY;

    protected override void OnDpiChanged(DpiScale oldDpi, DpiScale newDpi)
    {
        base.OnDpiChanged(oldDpi, newDpi);
        ApplyMonitorBounds(new WindowInteropHelper(this).Handle);
        UpdateSelectionVisuals();
    }

    private void OnSourceInitialized(object? sender, EventArgs e)
    {
        var handle = new WindowInteropHelper(this).Handle;
        ApplyMonitorBounds(handle);
        var exStyle = NativeMethods.GetWindowLongPtr(handle, NativeMethods.GWL_EXSTYLE).ToInt64();
        NativeMethods.SetWindowLongPtr(handle, NativeMethods.GWL_EXSTYLE,
            new IntPtr(exStyle | NativeMethods.WS_EX_TOOLWINDOW));
    }

    private void ApplyMonitorBounds(IntPtr handle)
    {
        var b = _monitor.Bounds;
        NativeMethods.SetWindowPos(handle, IntPtr.Zero, b.X, b.Y, b.Width, b.Height,
            NativeMethods.SWP_NOZORDER | NativeMethods.SWP_NOACTIVATE);
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        ApplyMonitorBounds(new WindowInteropHelper(this).Handle);
        RedrawDim(null);
        _hintTimer.Start();
        Activate();
        Focus();
    }

    public void ShowOnMonitor(bool activate)
    {
        Show();
        var handle = new WindowInteropHelper(this).Handle;
        NativeMethods.ShowWindow(handle, NativeMethods.SW_SHOW);
        NativeMethods.SetWindowPos(handle, NativeMethods.HWND_TOPMOST, _monitor.Bounds.X, _monitor.Bounds.Y,
            _monitor.Bounds.Width, _monitor.Bounds.Height, NativeMethods.SWP_SHOWWINDOW);
        if (activate)
        {
            Activate();
            Focus();
        }
    }

    private void OnPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            e.Handled = true;
            Cancel();
        }
    }

    private Point ToPhysical(Point dip) => new(dip.X * DpiScaleX, dip.Y * DpiScaleY);

    private Point ToDip(Point physical) => new(physical.X / DpiScaleX, physical.Y / DpiScaleY);

    private Point ClampToMonitor(Point physical)
    {
        var w = _monitor.Bounds.Width;
        var h = _monitor.Bounds.Height;
        return new Point(Math.Clamp(physical.X, 0, w), Math.Clamp(physical.Y, 0, h));
    }

    private void OnMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (_finished || IsInputFinished)
        {
            return;
        }

        HideHint();
        _startPhysical = ClampToMonitor(ToPhysical(e.GetPosition(this)));
        _currentPhysical = _startPhysical;
        _dragging = true;
        CaptureMouse();
        UpdateSelectionVisuals();
        e.Handled = true;
    }

    private void OnMouseMove(object sender, MouseEventArgs e)
    {
        if (!_dragging)
        {
            return;
        }

        _currentPhysical = ClampToMonitor(ToPhysical(e.GetPosition(this)));
        UpdateSelectionVisuals();
    }

    private void OnMouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (!_dragging || _finished)
        {
            return;
        }

        _dragging = false;
        ReleaseMouseCapture();
        _currentPhysical = ClampToMonitor(ToPhysical(e.GetPosition(this)));

        var rect = GetSelectionRect();
        if (rect.Width < MinSelectionSize || rect.Height < MinSelectionSize)
        {
            RedrawDim(null);
            _dragging = false;
            _startPhysical = _currentPhysical = null;
            HideOutline();
            SizeBadge.Visibility = Visibility.Collapsed;
            return;
        }

        _finished = true;
        IsInputFinished = true;
        Cursor = Cursors.AppStarting;
        _hintTimer.Stop();
        SelectionCompleted?.Invoke(this, rect);
    }

    private void Cancel()
    {
        if (_finished)
        {
            return;
        }

        _finished = true;
        if (IsMouseCaptured)
        {
            ReleaseMouseCapture();
        }

        SelectionCancelled?.Invoke(this, EventArgs.Empty);
    }

    private Int32Rect GetSelectionRect()
    {
        if (_startPhysical is not { } start || _currentPhysical is not { } current)
        {
            return Int32Rect.Empty;
        }

        var x = (int)Math.Round(Math.Min(start.X, current.X));
        var y = (int)Math.Round(Math.Min(start.Y, current.Y));
        var w = (int)Math.Round(Math.Abs(current.X - start.X));
        var h = (int)Math.Round(Math.Abs(current.Y - start.Y));
        return new Int32Rect(
            Math.Clamp(x, 0, _monitor.Bounds.Width),
            Math.Clamp(y, 0, _monitor.Bounds.Height),
            Math.Max(0, w),
            Math.Max(0, h));
    }

    private void UpdateSelectionVisuals()
    {
        var rect = GetSelectionRect();
        if (rect.Width <= 0 || rect.Height <= 0)
        {
            RedrawDim(null);
            HideOutline();
            SizeBadge.Visibility = Visibility.Collapsed;
            return;
        }

        RedrawDim(ToDipRect(rect));
        PositionOutline(ToDipRect(rect));
        UpdateBadge(rect);
    }

    private Rect ToDipRect(Int32Rect rect) =>
        new(rect.X / DpiScaleX, rect.Y / DpiScaleY, rect.Width / DpiScaleX, rect.Height / DpiScaleY);

    private void RedrawDim(Rect? hole)
    {
        var width = RootGrid.ActualWidth;
        var height = RootGrid.ActualHeight;
        if (width <= 0 || height <= 0)
        {
            return;
        }

        if (hole is not { Width: > 0, Height: > 0 } h)
        {
            PositionRect((System.Windows.Shapes.Rectangle)DimTop, 0, 0, width, height);
            HideRect(DimBottom);
            HideRect(DimLeft);
            HideRect(DimRight);
            return;
        }

        PositionRect(DimTop, 0, 0, width, h.Top);
        PositionRect(DimBottom, 0, h.Bottom, width, Math.Max(0, height - h.Bottom));
        PositionRect(DimLeft, 0, h.Top, h.Left, h.Height);
        PositionRect(DimRight, h.Right, h.Top, Math.Max(0, width - h.Right), h.Height);
    }

    private void HideRect(UIElement element) => element.Visibility = Visibility.Collapsed;

    private void PositionOutline(Rect rect)
    {
        var w = Math.Max(0, rect.Width);
        var h = Math.Max(0, rect.Height);
        PositionRect(SelectionOutline, rect.Left, rect.Top, w, h);
        PositionRect(SelectionOutlineOuter, rect.Left - 1, rect.Top - 1, w + 2, h + 2);
        SelectionOutline.Visibility = Visibility.Visible;
        SelectionOutlineOuter.Visibility = Visibility.Visible;
    }

    private static void PositionRect(System.Windows.Shapes.Rectangle rectangle,
        double left, double top, double width, double height)
    {
        Canvas.SetLeft(rectangle, left);
        Canvas.SetTop(rectangle, top);
        rectangle.Width = Math.Max(0, width);
        rectangle.Height = Math.Max(0, height);
        rectangle.Visibility = width > 0 && height > 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private void HideOutline()
    {
        SelectionOutline.Visibility = Visibility.Collapsed;
        SelectionOutlineOuter.Visibility = Visibility.Collapsed;
    }

    private void UpdateBadge(Int32Rect rect)
    {
        var text = $"{rect.Width} × {rect.Height}";
        if (!Equals(SizeBadgeText.Text, text))
        {
            SizeBadgeText.Text = text;
        }

        SizeBadge.Visibility = Visibility.Visible;
        SizeBadge.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        var badge = SizeBadge.DesiredSize;

        var rectDip = ToDipRect(rect);
        var left = rectDip.Right - badge.Width;
        var top = rectDip.Bottom + BadgeOffset / DpiScaleY;
        if (top + badge.Height > RootGrid.ActualHeight)
        {
            top = rectDip.Bottom - badge.Height - BadgeOffset / DpiScaleY;
        }

        left = Math.Max(0, Math.Min(left, RootGrid.ActualWidth - badge.Width));
        top = Math.Max(0, Math.Min(top, RootGrid.ActualHeight - badge.Height));
        SizeBadge.Margin = new Thickness(left, top, 0, 0);
    }

    private void HideHint()
    {
        _hintTimer.Stop();
        if (HintBorder.Visibility != Visibility.Visible)
        {
            return;
        }

        if (!SystemParameters.ClientAreaAnimation)
        {
            HintBorder.Visibility = Visibility.Collapsed;
            return;
        }

        var fade = new DoubleAnimation(0, TimeSpan.FromMilliseconds(200));
        fade.Completed += (_, _) => HintBorder.Visibility = Visibility.Collapsed;
        HintBorder.BeginAnimation(OpacityProperty, fade);
    }
}
