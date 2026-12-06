using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Effects;

namespace Snipglass.Services;

/// <summary>
/// Swaps the liquid glass brushes between light and dark. Values are written to the
/// application resources so every DynamicResource reference updates immediately.
/// </summary>
/// <remarks>
/// <see cref="SetTransparency"/> replaces only the glass tint and sheen brushes, so dragging the
/// transparency slider updates every glass surface live at little cost.
/// </remarks>
public static class GlassPalette
{
    public const double DefaultTransparency = 0.6;

    private static bool _dark;
    private static bool _applied;

    /// <summary>0 = nearly opaque frosted glass, 1 = crystal-clear liquid glass.</summary>
    public static double Transparency { get; private set; } = DefaultTransparency;

    public static event EventHandler? ThemeApplied;

    public static void SetTransparency(double transparency)
    {
        Transparency = Math.Clamp(double.IsFinite(transparency) ? transparency : DefaultTransparency, 0, 1);
        UpdateTints();
    }

    // Alpha (0..1) of the glass tints for the given theme and transparency.
    // Light glass keeps a brighter frost floor so dark ink stays legible even over dark wallpapers;
    // dark glass can go clearer because white text + soft dark halo retains contrast (like iOS Liquid Glass).
    public static (double Surface, double Window, double Card) TintAlphas(bool dark, double transparency)
    {
        var t = Math.Clamp(transparency, 0, 1);
        return dark
            ? (0.92 - 0.72 * t, 0.92 - 0.72 * t, 0.12 - 0.06 * t)
            : (0.94 - 0.62 * t, 0.94 - 0.62 * t, 0.64 - 0.44 * t);
    }

    public static void Apply(bool dark)
    {
        if (Application.Current is not { } app)
        {
            return;
        }

        _dark = dark;
        _applied = true;
        var r = app.Resources;

        UpdateTints();

        r["GlassFallbackBrush"] = Solid(dark ? "#F51C1C1E" : "#F7F7F7F9");
        r["GlassRimBrush"] = dark
            ? Diagonal("#73FFFFFF", "#24FFFFFF", "#12FFFFFF", "#40FFFFFF")
            : Diagonal("#F5FFFFFF", "#78FFFFFF", "#33FFFFFF", "#99FFFFFF");
        r["GlassCardRimBrush"] = Vertical(dark ? "#30FFFFFF" : "#D9FFFFFF", dark ? "#12FFFFFF" : "#55FFFFFF", 1);
        r["GlassTextPrimaryBrush"] = Solid(dark ? "#FFFFFFFF" : "#FF111114");
        r["GlassTextSecondaryBrush"] = Solid(dark ? "#D6FFFFFF" : "#BD1C1C1E");
        r["GlassAccentBrush"] = Solid(dark ? "#FF0A84FF" : "#FF007AFF");
        r["GlassSuccessBrush"] = Solid(dark ? "#FF30D158" : "#FF34C759");
        r["GlassWarningBrush"] = Solid(dark ? "#FFFF9F0A" : "#FFFF9500");
        r["GlassDangerBrush"] = Solid(dark ? "#FFFF453A" : "#FFFF3B30");

        // Interactive pills (chips, switches, segmented track, close button) use a visible fill + subtle rim
        // so they never disappear over contrasting dark/bright backgrounds.
        r["GlassControlBrush"] = Solid(dark ? "#38FFFFFF" : "#29000000");
        r["GlassControlHoverBrush"] = Solid(dark ? "#52FFFFFF" : "#3D000000");
        r["GlassControlPressedBrush"] = Solid(dark ? "#6BFFFFFF" : "#52000000");
        r["GlassControlRimBrush"] = Solid(dark ? "#38FFFFFF" : "#80FFFFFF");
        r["GlassSeparatorBrush"] = Solid(dark ? "#26FFFFFF" : "#241C1C1E");
        r["GlassSwitchOffBrush"] = Solid(dark ? "#4DFFFFFF" : "#3B000000");
        r["GlassSegmentSelectedBrush"] = Solid(dark ? "#BF505056" : "#EBFFFFFF");
        r["GlassButtonSheenBrush"] = Vertical(dark ? "#2EFFFFFF" : "#40FFFFFF", "#00FFFFFF", 0.55);

        // Tight, crisp contrast halo behind glass text (dark shadow for white text, soft white glow for dark text).
        var textHalo = dark
            ? new DropShadowEffect { Color = Colors.Black, BlurRadius = 4, ShadowDepth = 1, Direction = 270, Opacity = 0.68 }
            : new DropShadowEffect { Color = Colors.White, BlurRadius = 5, ShadowDepth = 0, Direction = 270, Opacity = 0.85 };
        textHalo.Freeze();
        r["GlassTextShadowEffect"] = textHalo;

        ThemeApplied?.Invoke(null, EventArgs.Empty);
    }

    private static void UpdateTints()
    {
        if (Application.Current is not { } app || !_applied)
        {
            return;
        }

        // Resource dictionaries freeze brushes, so swap in new ones; only the tint and sheen keys change.
        var (surface, window, card) = TintAlphas(_dark, Transparency);
        var sheenTopAlpha = _dark ? 0.14 - 0.04 * Transparency : 0.30 - 0.14 * Transparency;

        var r = app.Resources;
        r["GlassTintBrush"] = Tint(_dark ? Color.FromRgb(0x18, 0x18, 0x1B) : Color.FromRgb(0xFA, 0xFA, 0xFC), surface);
        r["GlassWindowTintBrush"] = Tint(_dark ? Color.FromRgb(0x14, 0x14, 0x17) : Color.FromRgb(0xF4, 0xF4, 0xF8), window);
        r["GlassCardBrush"] = Tint(Colors.White, card);
        r["GlassSheenBrush"] = VerticalAlpha(Colors.White, sheenTopAlpha, 0.45);
    }

    private static SolidColorBrush Tint(Color rgb, double alpha)
    {
        var brush = new SolidColorBrush(Color.FromArgb((byte)Math.Round(Math.Clamp(alpha, 0, 1) * 255), rgb.R, rgb.G, rgb.B));
        brush.Freeze();
        return brush;
    }

    private static LinearGradientBrush VerticalAlpha(Color rgb, double topAlpha, double bottomOffset)
    {
        var a = (byte)Math.Round(Math.Clamp(topAlpha, 0, 1) * 255);
        var brush = new LinearGradientBrush
        {
            StartPoint = new Point(0, 0),
            EndPoint = new Point(0, 1),
            GradientStops =
            {
                new GradientStop(Color.FromArgb(a, rgb.R, rgb.G, rgb.B), 0),
                new GradientStop(Color.FromArgb(0, rgb.R, rgb.G, rgb.B), bottomOffset)
            }
        };
        brush.Freeze();
        return brush;
    }

    private static Color Parse(string hex) => (Color)ColorConverter.ConvertFromString(hex);

    private static SolidColorBrush Solid(string hex)
    {
        var brush = new SolidColorBrush(Parse(hex));
        brush.Freeze();
        return brush;
    }

    private static LinearGradientBrush Vertical(string top, string bottom, double bottomOffset)
    {
        var brush = new LinearGradientBrush
        {
            StartPoint = new Point(0, 0),
            EndPoint = new Point(0, 1),
            GradientStops =
            {
                new GradientStop(Parse(top), 0),
                new GradientStop(Parse(bottom), bottomOffset)
            }
        };
        brush.Freeze();
        return brush;
    }

    private static LinearGradientBrush Diagonal(string a, string b, string c, string d)
    {
        var brush = new LinearGradientBrush
        {
            StartPoint = new Point(0, 0),
            EndPoint = new Point(1, 1),
            GradientStops =
            {
                new GradientStop(Parse(a), 0),
                new GradientStop(Parse(b), 0.35),
                new GradientStop(Parse(c), 0.65),
                new GradientStop(Parse(d), 1)
            }
        };
        brush.Freeze();
        return brush;
    }
}
