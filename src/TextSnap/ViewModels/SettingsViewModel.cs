using CommunityToolkit.Mvvm.ComponentModel;
using TextSnap.Models;
using TextSnap.Services;

namespace TextSnap.ViewModels;

public partial class SettingsViewModel : ObservableObject
{
    private readonly SettingsService _settings;
    private readonly IOcrService _ocr;
    private readonly AutostartService _autostartService;

    [ObservableProperty]
    private Hotkey _hotkey;

    [ObservableProperty]
    private string? _ocrLanguage;

    [ObservableProperty]
    private bool _showResultWindow;

    [ObservableProperty]
    private bool _mergeLinesDefault;

    [ObservableProperty]
    private bool _enterCopies;

    [ObservableProperty]
    private bool _autostart;

    [ObservableProperty]
    private AppThemeMode _theme;

    public SettingsViewModel(SettingsService settings, IOcrService ocr, AutostartService autostart)
    {
        _settings = settings;
        _ocr = ocr;
        _autostartService = autostart;

        var s = settings.Settings;
        _hotkey = Hotkey.TryParse(s.Hotkey) is { } parsed ? parsed : Hotkey.Default;
        _ocrLanguage = s.OcrLanguage;
        _showResultWindow = s.ShowResultWindow;
        _mergeLinesDefault = s.MergeLinesDefault;
        _enterCopies = s.EnterCopies;
        _autostart = s.Autostart;
        _theme = s.Theme;
    }

    public IReadOnlyList<OcrLanguage> AvailableLanguages => _ocr.GetAvailableLanguages();

    public bool HasAnyOcrLanguage => AvailableLanguages.Count > 0;

    partial void OnShowResultWindowChanged(bool value) =>
        _settings.Update(s => s.ShowResultWindow = value);

    partial void OnMergeLinesDefaultChanged(bool value) =>
        _settings.Update(s => s.MergeLinesDefault = value);

    partial void OnEnterCopiesChanged(bool value) =>
        _settings.Update(s => s.EnterCopies = value);

    partial void OnAutostartChanged(bool value)
    {
        _settings.Update(s => s.Autostart = value);
        _autostartService.SetEnabled(value);
    }

    partial void OnThemeChanged(AppThemeMode value) =>
        _settings.Update(s => s.Theme = value);

    partial void OnOcrLanguageChanged(string? value) =>
        _settings.Update(s => s.OcrLanguage = value);

    public void PersistHotkey(Hotkey hotkey) =>
        _settings.Update(s => s.Hotkey = hotkey.ToString());
}
