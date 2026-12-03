namespace TextSnap.Models;

public sealed class AppSettings
{
    public string Hotkey { get; set; } = "Win+Shift+Q";

    // null = Auto (user profile languages).
    public string? OcrLanguage { get; set; }

    public bool MergeLinesDefault { get; set; }

    public bool EnterCopies { get; set; } = true;

    public bool ShowResultWindow { get; set; } = true;

    public bool Autostart { get; set; }

    public AppThemeMode Theme { get; set; } = AppThemeMode.System;
}

public enum AppThemeMode
{
    System,
    Light,
    Dark
}
