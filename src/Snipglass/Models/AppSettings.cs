namespace Snipglass.Models;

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

    // null = Auto (OS UI language), or one of LocalizationService.SupportedLanguages ("en", "ru", "de", "es", "fr", "pt", "zh-Hans", "ja", "ko").
    public string? UiLanguage { get; set; }

    // Glass transparency: 0 = nearly opaque, 1 = most transparent.
    public double GlassTransparency { get; set; } = 0.6;
}

public enum AppThemeMode
{
    System,
    Light,
    Dark
}
