using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Media3D;
using Snipglass.Services;

namespace Snipglass.Views.Controls;

/// <summary>Two desktop textures stay bound while only the sampling rectangle moves.</summary>
internal sealed class GlassRefraction : ShaderEffect
{
    private static readonly DependencyProperty DetailProperty =
        RegisterPixelShaderSamplerProperty("Detail", typeof(GlassRefraction), 0, SamplingMode.Bilinear);
    private static readonly DependencyProperty FrostProperty =
        RegisterPixelShaderSamplerProperty("Frost", typeof(GlassRefraction), 1, SamplingMode.Bilinear);
    private static readonly DependencyProperty ShapeProperty = DependencyProperty.Register(
        "Shape", typeof(Point4D), typeof(GlassRefraction), new UIPropertyMetadata(new Point4D(1, 1, 1, 1), PixelShaderConstantCallback(0)));
    private static readonly DependencyProperty ScreenProperty = DependencyProperty.Register(
        "Screen", typeof(Point4D), typeof(GlassRefraction), new UIPropertyMetadata(new Point4D(0, 0, 1, 1), PixelShaderConstantCallback(1)));

    private static readonly PixelShader Shader = LoadShader();

    private static PixelShader LoadShader()
    {
        var shader = new PixelShader { UriSource = new Uri("pack://application:,,,/Snipglass;component/Shaders/Glass.ps") };
        shader.Freeze();
        return shader;
    }

    public GlassRefraction()
    {
        PixelShader = Shader;
        UpdateShaderValue(DetailProperty);
        UpdateShaderValue(FrostProperty);
        UpdateShaderValue(ShapeProperty);
        UpdateShaderValue(ScreenProperty);
    }

    public void SetSource(GlassBackdrop? backdrop)
    {
        SetValue(DetailProperty, backdrop is null ? null : new ImageBrush(backdrop.Image));
        SetValue(FrostProperty, backdrop is null ? null : new ImageBrush(backdrop.Blurred));
    }

    public void SetShape(Size size, double radius)
    {
        radius = Math.Min(radius, 0.5 * Math.Min(size.Width, size.Height));
        SetValue(ShapeProperty, new Point4D(size.Width, size.Height, radius, Math.Clamp(radius * 0.72, 0.01, 18)));
    }

    public void SetScreen(Rect rect, Int32Rect bounds) =>
        SetValue(ScreenProperty, new Point4D((rect.X - bounds.X) / bounds.Width, (rect.Y - bounds.Y) / bounds.Height,
            rect.Width / bounds.Width, rect.Height / bounds.Height));
}
