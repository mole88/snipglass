using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using Snipglass.Models;
using Snipglass.Services;

namespace Snipglass.ViewModels;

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

    [ObservableProperty]
    private string? _uiLanguage;

    [ObservableProperty]
    private double _glassTransparency;

    private DispatcherTimer? _saveTransparencyTimer;
    private IReadOnlyList<OcrLanguage> _availableLanguages;

    public SettingsViewModel(SettingsService settings, IOcrService ocr, AutostartService autostart)
    {
        _settings = settings;
        _ocr = ocr;
        _autostartService = autostart;

        var s = settings.Settings;
        _hotkey = Hotkey.TryParse(s.Hotkey) is { } parsed ? parsed : Hotkey.Default;
        _ocrLanguage = LocalOcrService.NormalizeLanguageTag(s.OcrLanguage);
        _showResultWindow = s.ShowResultWindow;
        _mergeLinesDefault = s.MergeLinesDefault;
        _enterCopies = s.EnterCopies;
        _autostart = s.Autostart;
        _theme = s.Theme;
        _uiLanguage = LocalizationService.NormalizeTag(s.UiLanguage);
        _glassTransparency = Math.Clamp(s.GlassTransparency, 0, 1);
        _availableLanguages = _ocr.GetAvailableLanguages();
    }

    partial void OnGlassTransparencyChanged(double value)
    {
        // Applied immediately so the glass updates while the slider moves; saved once it settles.
        GlassPalette.SetTransparency(value);
        _saveTransparencyTimer ??= CreateSaveTimer();
        _saveTransparencyTimer.Stop();
        _saveTransparencyTimer.Start();
    }

    private DispatcherTimer CreateSaveTimer()
    {
        var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(400) };
        timer.Tick += (_, _) => FlushPendingSave();
        return timer;
    }

    /// <summary>Writes a pending transparency change to disk right away (e.g. when the window closes).</summary>
    public void FlushPendingSave()
    {
        if (_saveTransparencyTimer is not { IsEnabled: true } timer)
        {
            return;
        }

        timer.Stop();
        var value = GlassTransparency;
        _settings.Update(s => s.GlassTransparency = value);
    }

    public IReadOnlyList<OcrLanguage> AvailableLanguages => _availableLanguages;

    public bool HasAnyOcrLanguage => _availableLanguages.Count > 0;

    public bool CanResetHotkey => Hotkey != Hotkey.Default;

    public IReadOnlyList<OcrLanguage> RefreshLanguages()
    {
        _availableLanguages = _ocr.GetAvailableLanguages();
        OnPropertyChanged(nameof(AvailableLanguages));
        OnPropertyChanged(nameof(HasAnyOcrLanguage));
        return _availableLanguages;
    }

    partial void OnHotkeyChanged(Hotkey value) =>
        OnPropertyChanged(nameof(CanResetHotkey));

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

    partial void OnUiLanguageChanged(string? value) =>
        _settings.Update(s => s.UiLanguage = value);

    partial void OnOcrLanguageChanged(string? value) =>
        _settings.Update(s => s.OcrLanguage = value);

    public void PersistHotkey(Hotkey hotkey)
    {
        Hotkey = hotkey;
        _settings.Update(s => s.Hotkey = hotkey.ToString());
    }
}
