using System.Globalization;
using System.Resources;

namespace Snipglass.Resources;

public static class Strings
{
    private static readonly ResourceManager Manager =
        new("Snipglass.Resources.Strings", typeof(Strings).Assembly);

    public static CultureInfo? Culture { get; set; }

    private static string Get(string name) => Manager.GetString(name, Culture) ?? name;

    public static string AppName => Get("AppName");
    public static string TrayToolTipFormat => Get("Tray_ToolTipFormat");
    public static string Menu_Exit => Get("Menu_Exit");
    public static string Menu_Capture => Get("Menu_Capture");
    public static string Menu_LastResult => Get("Menu_LastResult");
    public static string Menu_Settings => Get("Menu_Settings");
    public static string Overlay_HintAction => Get("Overlay_HintAction");
    public static string CaptureErrorTitle => Get("Capture_ErrorTitle");
    public static string CaptureDebugSaved => Get("Capture_DebugSaved");
    public static string CaptureDebugFolder => Get("Capture_DebugFolder");

    public static string Result_Title => Get("Result_Title");
    public static string Result_Recognizing => Get("Result_Recognizing");
    public static string Result_NotFound => Get("Result_NotFound");
    public static string Result_CaptureAgain => Get("Result_CaptureAgain");
    public static string Result_Copy => Get("Result_Copy");
    public static string Result_Copied => Get("Result_Copied");
    public static string Result_Close => Get("Result_Close");
    public static string Result_MergeLines => Get("Result_MergeLines");
    public static string Result_Language => Get("Result_Language");
    public static string Result_OpenLanguageSettings => Get("Result_OpenLanguageSettings");
    public static string Result_CopyFailed => Get("Result_CopyFailed");
    public static string Result_CopyShortcutEnter => Get("Result_CopyShortcutEnter");
    public static string Result_CopyShortcutCtrlEnter => Get("Result_CopyShortcutCtrlEnter");
    public static string Result_MergeLinesActive => Get("Result_MergeLinesActive");
    public static string Result_MergeLinesInactive => Get("Result_MergeLinesInactive");
    public static string Result_LanguageUnavailable => Get("Result_LanguageUnavailable");
    public static string LinesWordOne => Get("Result_LinesWordOne");
    public static string LinesWordFew => Get("Result_LinesWordFew");
    public static string LinesWordMany => Get("Result_LinesWordMany");
    public static string CharsWordOne => Get("Result_CharsWordOne");
    public static string CharsWordFew => Get("Result_CharsWordFew");
    public static string CharsWordMany => Get("Result_CharsWordMany");

    public static string Settings_Title => Get("Settings_Title");
    public static string Settings_Hotkey => Get("Settings_Hotkey");
    public static string Settings_Reset => Get("Settings_Reset");
    public static string Settings_HotkeyBusy => Get("Settings_HotkeyBusy");
    public static string Settings_Language => Get("Settings_Language");
    public static string Settings_AutoLanguage => Get("Settings_AutoLanguage");
    public static string Ocr_LangRuEn => Get("Ocr_LangRuEn");
    public static string Ocr_LangLatin => Get("Ocr_LangLatin");
    public static string Ocr_LangCjk => Get("Ocr_LangCjk");
    public static string Ocr_LangKorean => Get("Ocr_LangKorean");
    public static string Settings_AddLanguage => Get("Settings_AddLanguage");
    public static string Settings_ShowResultWindow => Get("Settings_ShowResultWindow");
    public static string Settings_MergeLines => Get("Settings_MergeLines");
    public static string Settings_EnterCopies => Get("Settings_EnterCopies");
    public static string Settings_Autostart => Get("Settings_Autostart");
    public static string Settings_Theme => Get("Settings_Theme");
    public static string Settings_ThemeSystem => Get("Settings_ThemeSystem");
    public static string Settings_ThemeLight => Get("Settings_ThemeLight");
    public static string Settings_ThemeDark => Get("Settings_ThemeDark");
    public static string Settings_UiLanguage => Get("Settings_UiLanguage");
    public static string Settings_UiLanguageAuto => Get("Settings_UiLanguageAuto");
    public static string Settings_NoLanguages => Get("Settings_NoLanguages");
    public static string Settings_Transparency => Get("Settings_Transparency");

    public static string Hotkey_Prompt => Get("Hotkey_Prompt");
    public static string Hotkey_NeedModifier => Get("Hotkey_NeedModifier");
    public static string Hotkey_Invalid => Get("Hotkey_Invalid");
    public static string Hotkey_Busy => Get("Hotkey_Busy");

    public static string Ocr_Failed => Get("Ocr_Failed");
    public static string Ocr_LanguageNotInstalled => Get("Ocr_LanguageNotInstalled");

    // Kept as an alias so the toast and result window use the same wording.
    public static string Toast_CopiedTitle => Result_Copied;

    public static string AutoLanguageFull(string languageName) =>
        string.Format(Culture ?? CultureInfo.CurrentUICulture, Get("Settings_AutoLanguageFormat"), languageName);

    public static string OcrLanguageNotInstalled(string tag) =>
        string.Format(Culture ?? CultureInfo.CurrentUICulture, Get("Ocr_LanguageNotInstalledFormat"), tag);

    public static string MenuUpdateReady(string version) =>
        string.Format(Culture ?? CultureInfo.CurrentUICulture, Get("Menu_UpdateReady"), version);

    public static string HotkeyBusyNotification(string hotkey) =>
        string.Format(Culture ?? CultureInfo.CurrentUICulture, Get("Hotkey_BusyNotification"), hotkey);

    public static string FirstRunNotification(string hotkey) =>
        string.Format(Culture ?? CultureInfo.CurrentUICulture, Get("FirstRun_Notification"), hotkey);
}
