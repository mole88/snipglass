using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;
using Snipglass.Interop;
using Snipglass.Models;
using Snipglass.Services;

namespace Snipglass.Views;

public partial class OverlayWindow : Window
{
    private const int MinSelectionSize = 6;

    // Large enough to cover any monitor; the dim layer itself is stretched by layout,
    // so its coverage never depends on ActualWidth/ActualHeight being up to date.
    private static readonly Rect DimOuterBounds = new(-100_000, -100_000, 200_000, 200_000);

    private readonly MonitorInfo _monitor;
    private readonly DispatcherTimer _hintTimer;
    private readonly bool _showHint;
    private Point? _startPhysical;
    private Point? _currentPhysical;
    private bool _dragging;
    private bool _finished;

    public OverlayWindow(MonitorInfo monitor, BitmapSource snapshot, bool showHint = true, Int32Rect? windowBounds = null)
    {
        InitializeComponent();

        _monitor = monitor;
        _showHint = showHint;
        SnapshotImage.Source = snapshot;

        // Pre-size in DIPs before Show() so the layered HWND opens at the exact monitor bounds on frame 1.
        var scale = monitor.DpiScale > 0 ? monitor.DpiScale : 1.0;
        Left = monitor.Bounds.X / scale;
        Top = monitor.Bounds.Y / scale;
        Width = monitor.Bounds.Width / scale;
        Height = monitor.Bounds.Height / scale;

        if (showHint)
        {
            HintGlass.Backdrop = CreateHintBackdrop(snapshot, monitor, scale);
        }
        else
        {
            HintHost.Visibility = Visibility.Collapsed;
        }

        _hintTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(3500) };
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

    // Blurs only the small top-center strip behind the hint pill (<1 ms), so the glass hint is ready on frame 1.
    private static GlassBackdrop CreateHintBackdrop(BitmapSource snapshot, MonitorInfo monitor, double scale)
    {
        var stripWidth = (int)Math.Ceiling(460 * scale);
        var stripHeight = (int)Math.Ceiling(120 * scale);
        var x = Math.Max(0, (snapshot.PixelWidth - stripWidth) / 2);
        var localRegion = new Int32Rect(x, 0, Math.Min(stripWidth, snapshot.PixelWidth - x),
            Math.Min(stripHeight, snapshot.PixelHeight));
        return GlassBackdrop.FromSnapshotRegion(snapshot, monitor.Bounds, localRegion);
    }

    protected override void OnDpiChanged(DpiScale oldDpi, DpiScale newDpi)
    {
        base.OnDpiChanged(oldDpi, newDpi);
        ApplyMonitorBounds(new WindowInteropHelper(this).Handle);
        UpdateSelectionVisuals();
    }

    private void OnSourceInitialized(object? sender, EventArgs e)
    {
        var handle = new WindowInteropHelper(this).Handle;
        var exStyle = NativeMethods.GetWindowLongPtr(handle, NativeMethods.GWL_EXSTYLE).ToInt64();
        NativeMethods.SetWindowLongPtr(handle, NativeMethods.GWL_EXSTYLE,
            new IntPtr(exStyle | NativeMethods.WS_EX_TOOLWINDOW));
        ApplyMonitorBounds(handle);
    }

    private void ApplyMonitorBounds(IntPtr handle)
    {
        var b = _monitor.Bounds;
        NativeMethods.SetWindowPos(handle, NativeMethods.HWND_TOPMOST, b.X, b.Y, b.Width, b.Height,
            NativeMethods.SWP_NOACTIVATE);
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        ApplyMonitorBounds(new WindowInteropHelper(this).Handle);
        RedrawDim(null);
        if (_showHint)
        {
            HintGlass.RefreshBackdrop();
            _hintTimer.Start();
        }

        Activate();
        Focus();
    }

    public void ShowOnMonitor(bool activate)
    {
        Show();
        var handle = new WindowInteropHelper(this).Handle;
        var b = _monitor.Bounds;
        NativeMethods.SetWindowPos(handle, NativeMethods.HWND_TOPMOST, b.X, b.Y, b.Width, b.Height,
            NativeMethods.SWP_SHOWWINDOW | (activate ? 0u : NativeMethods.SWP_NOACTIVATE));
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
            _startPhysical = _currentPhysical = null;
            RedrawDim(null);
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

        var dipRect = ToDipRect(rect);
        RedrawDim(dipRect);
        PositionOutline(dipRect);
        UpdateBadge(rect);
    }

    private Rect ToDipRect(Int32Rect rect) =>
        new(rect.X / DpiScaleX, rect.Y / DpiScaleY, rect.Width / DpiScaleX, rect.Height / DpiScaleY);

    private void RedrawDim(Rect? hole)
    {
        if (hole is not { Width: > 0, Height: > 0 } h)
        {
            DimRect.Clip = null;
            return;
        }

        var clip = new GeometryGroup { FillRule = FillRule.EvenOdd };
        clip.Children.Add(new RectangleGeometry(DimOuterBounds));
        clip.Children.Add(new RectangleGeometry(h));
        clip.Freeze();
        DimRect.Clip = clip;
    }

    private void PositionOutline(Rect rect)
    {
        var w = Math.Max(0, rect.Width);
        var h = Math.Max(0, rect.Height);
        PositionRect(SelectionOutline, rect.Left, rect.Top, w, h);
        PositionRect(SelectionOutlineOuter, rect.Left - 1, rect.Top - 1, w + 2, h + 2);
    }

    private static void PositionRect(Rectangle rectangle, double left, double top, double width, double height)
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

        var placement = BadgeLayout.Place(
            ToDipRect(rect),
            badge,
            new Size(_monitor.Bounds.Width / DpiScaleX, _monitor.Bounds.Height / DpiScaleY));
        Canvas.SetLeft(SizeBadge, placement.Left);
        Canvas.SetTop(SizeBadge, placement.Top);
    }

    private void HideHint()
    {
        _hintTimer.Stop();
        if (HintHost.Visibility != Visibility.Visible)
        {
            return;
        }

        if (!SystemParameters.ClientAreaAnimation)
        {
            HintHost.Visibility = Visibility.Collapsed;
            return;
        }

        var fade = new DoubleAnimation(0, TimeSpan.FromMilliseconds(200));
        fade.Completed += (_, _) => HintHost.Visibility = Visibility.Collapsed;
        HintHost.BeginAnimation(OpacityProperty, fade);
    }
}
