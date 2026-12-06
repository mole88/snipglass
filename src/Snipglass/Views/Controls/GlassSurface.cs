using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using Snipglass.Services;

namespace Snipglass.Views.Controls;

/// <summary>
/// Liquid-glass panel: a pre-blurred piece of the screen behind it, a translucent tint,
/// a soft top sheen and a light rim. Without a backdrop it falls back to a near-opaque tint.
/// Children are placed on top of the glass layers.
/// </summary>
/// <remarks>
/// The backdrop is blurred once (see <see cref="GlassBackdrop.Blurred"/>); following the window only
/// updates the brush viewbox, which is cheap enough to do on every move.
/// </remarks>
public class GlassSurface : Grid
{
    public static readonly DependencyProperty CornerRadiusProperty = DependencyProperty.Register(
        nameof(CornerRadius), typeof(double), typeof(GlassSurface),
        new FrameworkPropertyMetadata(20.0, (d, _) => ((GlassSurface)d).UpdateShape()));

    public static readonly DependencyProperty BackdropProperty = DependencyProperty.Register(
        nameof(Backdrop), typeof(GlassBackdrop), typeof(GlassSurface),
        new FrameworkPropertyMetadata(null, (d, _) => ((GlassSurface)d).OnBackdropChanged()));

    private readonly ImageBrush _brush;
    private readonly Rectangle _backdrop;
    private readonly Border _tint;
    private readonly Border _sheen;
    private readonly Border _rim;
    private BitmapSource? _image;
    private Window? _window;
    private Rect _lastViewbox = Rect.Empty;

    public GlassSurface()
    {
        Background = Brushes.Transparent;

        _brush = new ImageBrush
        {
            Stretch = Stretch.Fill,
            ViewboxUnits = BrushMappingMode.Absolute,
            TileMode = TileMode.None
        };

        _backdrop = new Rectangle
        {
            Fill = _brush,
            IsHitTestVisible = false,
            Visibility = Visibility.Collapsed
        };
        RenderOptions.SetBitmapScalingMode(_backdrop, BitmapScalingMode.Linear);

        _tint = new Border { IsHitTestVisible = false };
        _sheen = new Border { IsHitTestVisible = false };
        _sheen.SetResourceReference(Border.BackgroundProperty, "GlassSheenBrush");
        _rim = new Border { IsHitTestVisible = false, BorderThickness = new Thickness(1) };
        _rim.SetResourceReference(Border.BorderBrushProperty, "GlassRimBrush");

        SetZIndex(_backdrop, -30);
        SetZIndex(_tint, -20);
        SetZIndex(_sheen, -10);
        SetZIndex(_rim, 1000);

        Children.Add(_backdrop);
        Children.Add(_tint);
        Children.Add(_sheen);
        Children.Add(_rim);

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

    /// <summary>Re-aligns the backdrop with the current on-screen position. Cheap; safe to call often.</summary>
    public void RefreshBackdrop() => UpdateViewbox();

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        _window = Window.GetWindow(this);
        if (_window is not null)
        {
            _window.LocationChanged += OnWindowChanged;
            _window.SizeChanged += OnWindowChanged;
        }

        UpdateShape();
        UpdateViewbox();
    }

    private void OnUnloaded(object sender, RoutedEventArgs e)
    {
        if (_window is not null)
        {
            _window.LocationChanged -= OnWindowChanged;
            _window.SizeChanged -= OnWindowChanged;
            _window = null;
        }
    }

    private void OnWindowChanged(object? sender, EventArgs e) => UpdateViewbox();

    private void OnBackdropChanged()
    {
        var backdrop = Backdrop;
        var image = backdrop?.Blurred;
        _image = image;
        _brush.ImageSource = image;
        _backdrop.Visibility = backdrop is null ? Visibility.Collapsed : Visibility.Visible;
        _tint.SetResourceReference(Border.BackgroundProperty, backdrop is null ? "GlassFallbackBrush" : "GlassTintBrush");
        _lastViewbox = Rect.Empty;
        UpdateViewbox();
    }

    private void UpdateShape()
    {
        var radius = Math.Max(0, CornerRadius);
        var corners = new CornerRadius(radius);
        _tint.CornerRadius = corners;
        _sheen.CornerRadius = corners;
        _rim.CornerRadius = corners;

        if (ActualWidth > 0 && ActualHeight > 0)
        {
            var clip = new RectangleGeometry(new Rect(0, 0, ActualWidth, ActualHeight), radius, radius);
            clip.Freeze();
            Clip = clip;
        }
    }

    private void UpdateViewbox()
    {
        if (Backdrop is not { } backdrop || _image is not { } image || ActualWidth <= 0 || ActualHeight <= 0)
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
        var viewbox = backdrop.ToImageRect(screenRect, image);
        if (viewbox == _lastViewbox)
        {
            return;
        }

        _lastViewbox = viewbox;
        _brush.Viewbox = viewbox;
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
