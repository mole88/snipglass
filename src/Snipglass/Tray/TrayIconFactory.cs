using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Win32;
using Icon = System.Drawing.Icon;
using Point = System.Windows.Point;

namespace Snipglass.Tray;

internal static class TrayIconFactory
{
    private const int Size = 32;

    public static bool IsLightTaskbar()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(
                @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
            return key?.GetValue("SystemUsesLightTheme") is int value && value != 0;
        }
        catch
        {
            return false;
        }
    }

    public static Icon Create(bool forLightTaskbar)
    {
        var png = RenderPng(forLightTaskbar
            ? System.Windows.Media.Color.FromRgb(0x20, 0x20, 0x20)
            : System.Windows.Media.Colors.White);
        return LoadAsIcon(png);
    }

    public static ImageSource CreateAppIcon()
    {
        const int iconSize = 64;
        var visual = new DrawingVisual();
        using (var dc = visual.RenderOpen())
        {
            var bg = new LinearGradientBrush(
                System.Windows.Media.Color.FromRgb(0x00, 0x78, 0xD4),
                System.Windows.Media.Color.FromRgb(0x00, 0x5A, 0x9E),
                new Point(0, 0),
                new Point(1, 1));
            bg.Freeze();
            dc.DrawRoundedRectangle(bg, null, new Rect(4, 4, iconSize - 8, iconSize - 8), 12, 12);

            var fg = Brushes.White;
            var pen = new Pen(fg, 3.6)
            {
                StartLineCap = PenLineCap.Round,
                EndLineCap = PenLineCap.Round
            };
            pen.Freeze();

            const double inset = 15;
            const double arm = 10;
            double s = iconSize;
            dc.DrawLine(pen, new Point(inset, inset), new Point(inset + arm, inset));
            dc.DrawLine(pen, new Point(inset, inset), new Point(inset, inset + arm));
            dc.DrawLine(pen, new Point(s - inset, inset), new Point(s - inset - arm, inset));
            dc.DrawLine(pen, new Point(s - inset, inset), new Point(s - inset, inset + arm));
            dc.DrawLine(pen, new Point(inset, s - inset), new Point(inset + arm, s - inset));
            dc.DrawLine(pen, new Point(inset, s - inset), new Point(inset, s - inset - arm));
            dc.DrawLine(pen, new Point(s - inset, s - inset), new Point(s - inset - arm, s - inset));
            dc.DrawLine(pen, new Point(s - inset, s - inset), new Point(s - inset, s - inset - arm));

            var text = new FormattedText(
                "T",
                System.Globalization.CultureInfo.InvariantCulture,
                FlowDirection.LeftToRight,
                new Typeface(new FontFamily("Segoe UI Variable Text, Segoe UI"), FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal),
                26,
                fg,
                1.0);
            dc.DrawText(text, new Point((s - text.Width) / 2, (s - text.Height) / 2 - 0.5));
        }

        var bitmap = new RenderTargetBitmap(iconSize, iconSize, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(visual);
        bitmap.Freeze();
        return bitmap;
    }

    private static byte[] RenderPng(System.Windows.Media.Color color)
    {
        var visual = new DrawingVisual();
        using (var dc = visual.RenderOpen())
        {
            var brush = new SolidColorBrush(color);
            brush.Freeze();
            var pen = new Pen(brush, 2.2)
            {
                StartLineCap = PenLineCap.Round,
                EndLineCap = PenLineCap.Round
            };
            pen.Freeze();

            const double inset = 2.75;
            const double arm = 8;
            double s = Size;
            var tl = new Point(inset, inset);
            var tr = new Point(s - inset, inset);
            var bl = new Point(inset, s - inset);
            var br = new Point(s - inset, s - inset);

            dc.DrawLine(pen, tl, new Point(inset + arm, inset));
            dc.DrawLine(pen, tl, new Point(inset, inset + arm));
            dc.DrawLine(pen, tr, new Point(s - inset - arm, inset));
            dc.DrawLine(pen, tr, new Point(s - inset, inset + arm));
            dc.DrawLine(pen, bl, new Point(inset + arm, s - inset));
            dc.DrawLine(pen, bl, new Point(inset, s - inset - arm));
            dc.DrawLine(pen, br, new Point(s - inset - arm, s - inset));
            dc.DrawLine(pen, br, new Point(s - inset, s - inset - arm));

            var text = new FormattedText(
                "T",
                System.Globalization.CultureInfo.InvariantCulture,
                FlowDirection.LeftToRight,
                new Typeface("Segoe UI"),
                16,
                brush,
                1.0);
            dc.DrawText(text, new Point((s - text.Width) / 2, (s - text.Height) / 2 - 0.5));
        }

        var bitmap = new RenderTargetBitmap(Size, Size, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(visual);

        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using var stream = new MemoryStream();
        encoder.Save(stream);
        return stream.ToArray();
    }

    private static Icon LoadAsIcon(byte[] png)
    {
        using var stream = new MemoryStream();
        using (var writer = new BinaryWriter(stream, System.Text.Encoding.UTF8, leaveOpen: true))
        {
            writer.Write((ushort)0);
            writer.Write((ushort)1);
            writer.Write((ushort)1);
            writer.Write((byte)Size);
            writer.Write((byte)Size);
            writer.Write((byte)0);
            writer.Write((byte)0);
            writer.Write((ushort)1);
            writer.Write((ushort)32);
            writer.Write((uint)png.Length);
            writer.Write((uint)22);
            writer.Write(png);
        }

        stream.Position = 0;
        return new Icon(stream);
    }
}
