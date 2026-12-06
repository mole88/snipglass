using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Win32;
using Icon = System.Drawing.Icon;

namespace Snipglass.Tray;

internal static class TrayIconFactory
{
    private const int TrayIconSize = 32;
    private const string IconResourceName = "Snipglass.Resources.snipglass.ico";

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

    public static Icon Create(bool forLightTaskbar = false)
    {
        using var stream = OpenIconStream();
        using var ms = new MemoryStream();
        stream.CopyTo(ms);
        ms.Position = 0;
        return new Icon(ms, new System.Drawing.Size(TrayIconSize, TrayIconSize));
    }

    public static ImageSource CreateAppIcon()
    {
        using var stream = OpenIconStream();
        var decoder = new IconBitmapDecoder(stream, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad);
        var frame = decoder.Frames.FirstOrDefault(f => f.PixelWidth == 64)
            ?? decoder.Frames.OrderByDescending(f => f.PixelWidth).First();
        if (frame.CanFreeze)
        {
            frame.Freeze();
        }

        return frame;
    }

    private static Stream OpenIconStream() =>
        typeof(TrayIconFactory).Assembly.GetManifestResourceStream(IconResourceName)
        ?? throw new InvalidOperationException($"Embedded icon resource '{IconResourceName}' was not found.");
}
