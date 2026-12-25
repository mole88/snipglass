using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using Snipglass.Models;
using Snipglass.Services;

namespace Snipglass.Views.Controls;

/// <summary>
/// A shared optical stack over the desktop (window roots) or an existing
/// capture (overlay hint and toast). Foreground controls stay sharp.
/// </summary>
public class GlassSurface : Grid
{
    public static readonly DependencyProperty CornerRadiusProperty = DependencyProperty.Register(
        nameof(CornerRadius), typeof(double), typeof(GlassSurface),
        new FrameworkPropertyMetadata(20.0, (d, _) => ((GlassSurface)d).UpdateShape()));

    public static readonly DependencyProperty BackdropProperty = DependencyProperty.Register(
        nameof(Backdrop), typeof(GlassBackdrop), typeof(GlassSurface),
        new FrameworkPropertyMetadata(null, (d, _) => ((GlassSurface)d).OnBackdropChanged()));

    private readonly GlassRefraction _lens = new();
    private readonly Rectangle _backdrop;
    private readonly Grid _material = new() { IsHitTestVisible = false };
    internal Border Tint { get; } = new() { IsHitTestVisible = false };
    private readonly GlassEdge _edge = new();
    private readonly Border _sheen;
    private readonly Border _rim;
    private DesktopGlass? _desktop;
    private Window? _window;
    private string _tintKey = "GlassTintBrush";

    public GlassSurface()
    {
        Background = Brushes.Transparent;

        _backdrop = new Rectangle
        {
            Fill = Brushes.White,
            Effect = _lens,
            IsHitTestVisible = false,
            Visibility = Visibility.Collapsed
        };
        RenderOptions.SetBitmapScalingMode(_backdrop, BitmapScalingMode.Linear);

        _sheen = new Border { IsHitTestVisible = false };
        _sheen.SetResourceReference(Border.BackgroundProperty, "GlassSheenBrush");
        _rim = new Border { IsHitTestVisible = false, BorderThickness = new Thickness(1) };
        _rim.SetResourceReference(Border.BorderBrushProperty, "GlassRimBrush");

        SetZIndex(_backdrop, -30);
        SetZIndex(_material, -20);
        SetZIndex(_edge, -5);

        Children.Add(_backdrop);
        _material.Children.Add(Tint);
        _material.Children.Add(_sheen);
        _material.Children.Add(_rim);
        Children.Add(_material);
        Children.Add(_edge);

        SizeChanged += (_, _) =>
        {
            UpdateShape();
            RefreshBackdrop();
        };
        Loaded += OnLoaded;
        Unloaded += OnUnloaded;

        OnBackdropChanged();
    }

    public double CornerRadius
    {
        get => (double)GetValue(CornerRadiusProperty);
        set => SetValue(CornerRadiusProperty, value);
    }

    public GlassBackdrop? Backdrop
    {
        get => (GlassBackdrop?)GetValue(BackdropProperty);
        set => SetValue(BackdropProperty, value);
    }

    internal void UseDesktop(Window window, string tintKey, CapturedRegion? capture = null)
    {
        _tintKey = tintKey;
        _material.CacheMode = new BitmapCache { SnapsToDevicePixels = true };
        Tint.SetResourceReference(Border.BackgroundProperty, tintKey);
        window.SourceInitialized += (_, _) =>
        {
            ThemeService.EnsureTransparentSurface(window);
            _desktop = DesktopGlass.TryCreate(window, capture);
            capture = null;
            Backdrop = _desktop?.Backdrop;
            if (_desktop is null)
            {
                Tint.SetResourceReference(Border.BackgroundProperty, "GlassFallbackBrush");
            }
        };
        window.Closed += (_, _) =>
        {
            _desktop?.Dispose();
            _desktop = null;
            Backdrop = null;
        };
    }

    public void RefreshBackdrop()
    {
        if (_window is { } window)
        {
            _edge.UpdateLighting(window.Left, window.Top);
        }

        UpdateViewbox();
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        _window = Window.GetWindow(this);
        if (_window is not null)
        {
            _window.LocationChanged += OnWindowChanged;
        }

        RefreshBackdrop();
    }

    private void OnUnloaded(object sender, RoutedEventArgs e)
    {
        if (_window is not null)
        {
            _window.LocationChanged -= OnWindowChanged;
            _window = null;
        }
    }

    private void OnWindowChanged(object? sender, EventArgs e) => RefreshBackdrop();

    private void OnBackdropChanged()
    {
        var backdrop = Backdrop;
        _lens.SetSource(backdrop);
        _backdrop.Visibility = backdrop is null ? Visibility.Collapsed : Visibility.Visible;
        Tint.SetResourceReference(Border.BackgroundProperty, backdrop is null ? "GlassFallbackBrush" : _tintKey);
        UpdateShape();
        UpdateViewbox();
    }

    private void UpdateShape()
    {
        var radius = Math.Max(0, CornerRadius);
        var corners = new CornerRadius(radius);
        Tint.CornerRadius = corners;
        _sheen.CornerRadius = corners;
        _rim.CornerRadius = corners;

        if (ActualWidth > 0 && ActualHeight > 0)
        {
            _edge.SetRadius(radius);
            _lens.SetShape(RenderSize, radius);
            Tint.OpacityMask = Backdrop is not null ? GlassEdge.CreateTintMask(RenderSize, radius) : null;
            // Clip the actual WPF surface. A native region queried during SizeToContent
            // can still have the previous height and crop the last row after OCR.
            var clip = new RectangleGeometry(new Rect(0, 0, ActualWidth, ActualHeight), radius, radius);
            clip.Freeze();
            Clip = clip;
        }
    }

    private void UpdateViewbox()
    {
        if (Backdrop is not { } backdrop || ActualWidth <= 0 || ActualHeight <= 0)
        {
            return;
        }

        Point topLeft;
        double scaleX = 1, scaleY = 1;

        if (PresentationSource.FromVisual(this) is not null)
        {
            try
            {
                topLeft = PointToScreen(new Point(0, 0));
            }
            catch (InvalidOperationException)
            {
                return;
            }

            var dpi = VisualTreeHelper.GetDpi(this);
            scaleX = dpi.DpiScaleX;
            scaleY = dpi.DpiScaleY;
        }
        else
        {
            // Not on screen (e.g. rendered to a bitmap): treat the root visual as the screen.
            var root = GetRoot(this);
            if (ReferenceEquals(root, this))
            {
                return;
            }

            topLeft = TransformToAncestor(root).Transform(new Point(0, 0));
        }

        var screenRect = new Rect(topLeft.X, topLeft.Y, ActualWidth * scaleX, ActualHeight * scaleY);
        _lens.SetScreen(screenRect, backdrop.ScreenBounds);
        if (_window is { IsVisible: true })
        {
            _desktop?.SetViewport(screenRect);
        }
    }

    private static Visual GetRoot(Visual visual)
    {
        DependencyObject current = visual;
        while (VisualTreeHelper.GetParent(current) is { } parent)
        {
            current = parent;
        }

        return (Visual)current;
    }
}
