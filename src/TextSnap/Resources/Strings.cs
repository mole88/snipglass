using System.Resources;

namespace TextSnap.Resources;

internal static class Strings
{
    private static readonly ResourceManager Manager =
        new("TextSnap.Resources.Strings", typeof(Strings).Assembly);

    private static string Get(string name) => Manager.GetString(name) ?? name;

    public static string AppName => Get("AppName");
    public static string TrayToolTipFormat => Get("TrayToolTipFormat");
    public static string MenuExit => Get("Menu_Exit");
    public static string MenuCapture => Get("Menu_Capture");
    public static string MenuLastResult => Get("Menu_LastResult");
    public static string MenuSettings => Get("Menu_Settings");
}
