using System.Windows;
using System.Windows.Media;

namespace Snipglass.Views.Controls;

/// <summary>
/// A rounded bevel. The tint thins out towards the edge, revealing more of the
/// live background. A narrow reflection and a wider, softer band share a light
/// direction. Only their brush transform changes while dragging.
/// </summary>
internal sealed class GlassEdge : FrameworkElement
{
    private readonly TranslateTransform _light = new();
    private readonly Pen _glint;
    private readonly Pen _scatter;
    private static readonly Pen InsideShadow = Shadow(0x17, 1.6);
    private static readonly Pen SoftShadow = Shadow(0x0B, 4);
    private double _radius;

    public GlassEdge()
    {
        IsHitTestVisible = false;
        _glint = new Pen(Reflection(0.96), 1.3);
        _scatter = new Pen(Reflection(0.25), 3.2);
    }

    private LinearGradientBrush Reflection(double opacity) => new()
    {
        MappingMode = BrushMappingMode.Absolute,
        StartPoint = new Point(-85, 0),
        EndPoint = new Point(285, 210),
        SpreadMethod = GradientSpreadMethod.Reflect,
        Transform = _light,
        Opacity = opacity,
        GradientStops =
        {
            new GradientStop(Colors.Transparent, 0),
            new GradientStop(Colors.White, 0.18),
            new GradientStop(Color.FromArgb(38, 255, 255, 255), 0.43),
            new GradientStop(Colors.Transparent, 0.72),
            new GradientStop(Color.FromArgb(208, 255, 255, 255), 1)
        }
    };

    private static Pen Shadow(byte opacity, double width)
    {
        var pen = new Pen(new SolidColorBrush(Color.FromArgb(opacity, 4, 9, 28)), width);
        pen.Freeze();
        return pen;
    }

    public void UpdateLighting(double left, double top)
    {
        if (double.IsFinite(left) && double.IsFinite(top))
        {
            _light.X = -0.46 * left;
            _light.Y = -0.46 * top;
        }
    }

    public void SetRadius(double radius)
    {
        if (_radius != radius)
        {
            _radius = radius;
            InvalidateVisual();
        }
    }

    protected override void OnRender(DrawingContext dc)
    {
        Stroke(SoftShadow, 3.6);
        Stroke(InsideShadow, 2.2);
        Stroke(_scatter, 1.6);
        Stroke(_glint, 0.75);

        void Stroke(Pen pen, double inset)
        {
            var bounds = new Rect(RenderSize);
            bounds.Inflate(-inset, -inset);
            if (!bounds.IsEmpty)
            {
                var radius = Math.Max(0, _radius - inset);
                dc.DrawRoundedRectangle(null, pen, bounds, radius, radius);
            }
        }
    }

    // Nested translucent silhouettes approximate the steep-to-flat thickness
    // profile of a rounded lens. Built only when the shape changes.
    public static Brush CreateTintMask(Size size, double radius)
    {
        var mask = new DrawingGroup();
        using (var dc = mask.Open())
        {
            var layer = new SolidColorBrush(Color.FromArgb(86, 255, 255, 255));
            for (var i = 0; i <= 8; i++)
            {
                var bounds = new Rect(size);
                bounds.Inflate(-i, -i);
                if (bounds.IsEmpty)
                {
                    break;
                }

                var r = Math.Max(0, radius - i);
                dc.DrawRoundedRectangle(i == 8 ? Brushes.White : layer, null, bounds, r, r);
            }
        }

        var brush = new DrawingBrush(mask);
        brush.Freeze();
        return brush;
    }
}
