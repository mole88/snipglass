using System.Resources;

namespace TextSnap.Resources;

public static class Strings
{
    private static readonly ResourceManager Manager =
        new("TextSnap.Resources.Strings", typeof(Strings).Assembly);

    private static string Get(string name) => Manager.GetString(name) ?? name;

    public static string AppName => Get("AppName");
    public static string TrayToolTipFormat => Get("Tray_ToolTipFormat");
    public static string Menu_Exit => Get("Menu_Exit");
    public static string Menu_Capture => Get("Menu_Capture");
    public static string Menu_LastResult => Get("Menu_LastResult");
    public static string Menu_Settings => Get("Menu_Settings");
    public static string OverlayHint => Get("Overlay_Hint");
    public static string CaptureErrorTitle => Get("Capture_ErrorTitle");
    public static string CaptureDebugSaved => Get("Capture_DebugSaved");
    public static string CaptureDebugFolder => Get("Capture_DebugFolder");

    public static string Result_Title => Get("Result_Title");
    public static string Result_Recognizing => Get("Result_Recognizing");
    public static string Result_NotFound => Get("Result_NotFound");
    public static string Result_NotFoundHint => Get("Result_NotFoundHint");
    public static string Result_CaptureAgain => Get("Result_CaptureAgain");
    public static string Result_Copy => Get("Result_Copy");
    public static string Result_Copied => Get("Result_Copied");
    public static string Result_Close => Get("Result_Close");
    public static string Result_MergeLines => Get("Result_MergeLines");
    public static string Result_Language => Get("Result_Language");
    public static string Result_OpenLanguageSettings => Get("Result_OpenLanguageSettings");
    public static string Result_CopyFailed => Get("Result_CopyFailed");
    public static string LinesWordOne => Get("Result_LinesWordOne");
    public static string LinesWordFew => Get("Result_LinesWordFew");
    public static string LinesWordMany => Get("Result_LinesWordMany");
    public static string CharsWordOne => Get("Result_CharsWordOne");
    public static string CharsWordFew => Get("Result_CharsWordFew");
    public static string CharsWordMany => Get("Result_CharsWordMany");
}
