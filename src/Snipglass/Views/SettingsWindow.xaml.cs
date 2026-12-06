using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Snipglass.Models;
using Snipglass.Resources;
using Snipglass.Services;
using Snipglass.Tray;
using Snipglass.ViewModels;
using Snipglass.Views.Controls;

namespace Snipglass.Views;

public partial class SettingsWindow : Window
{
    private const double CornerRadius = 16;

    private readonly SettingsViewModel _vm;
    private readonly HotkeyService _hotkeys;
    private readonly ThemeService _theme;
    private bool _suppressTheme;
    private bool _suppressUiLanguage;
    private Hotkey? _pausedHotkey;

    public SettingsWindow(SettingsViewModel viewModel, HotkeyService hotkeys, ThemeService theme)
    {
        InitializeComponent();

        _vm = viewModel;
        _hotkeys = hotkeys;
        _theme = theme;
        DataContext = _vm;
        Icon = TrayIconFactory.CreateAppIcon();

        HotkeyBoxControl.Hotkey = _vm.Hotkey;
        HotkeyBoxControl.HotkeyChanged += OnHotkeyChanged;
        HotkeyBoxControl.RecordingStarted += OnHotkeyRecordingStarted;
        HotkeyBoxControl.RecordingCancelled += OnHotkeyRecordingCancelled;

        LanguagePicker.SelectionChanged += (_, value) => _vm.OcrLanguage = value as string;
        PopulateLanguages();
        SelectTheme(_vm.Theme);
        SelectUiLanguage(_vm.UiLanguage);

        SourceInitialized += OnSourceInitialized;
        SizeChanged += (_, _) => WindowBlur.ApplyRoundedRegion(this, CornerRadius);
        DpiChanged += (_, _) => WindowBlur.ApplyRoundedRegion(this, CornerRadius);
        Activated += (_, _) => RefreshLanguages();
        KeyDown += OnWindowKeyDown;
        _theme.Applied += OnThemeApplied;
        Closed += (_, _) =>
        {
            _theme.Applied -= OnThemeApplied;
            _vm.FlushPendingSave();
        };
    }

    public event EventHandler<Hotkey>? HotkeyRegistered;
    public event EventHandler? UiLanguageChanged;

    private void OnThemeApplied(object? sender, EventArgs e)
    {
        // Keep the layered surface transparent and DWM blur active across theme switches.
        WindowBlur.EnsureTransparentSurface(this);
        if (new System.Windows.Interop.WindowInteropHelper(this).Handle != IntPtr.Zero)
        {
            WindowBlur.TryEnable(this);
            WindowBlur.ApplyRoundedRegion(this, CornerRadius);
        }
    }

    private void OnSourceInitialized(object? sender, EventArgs e)
    {
        if (!WindowBlur.TryEnable(this))
        {
            // No live blur available: use an opaque glass tint instead.
            WindowTint.SetResourceReference(System.Windows.Controls.Border.BackgroundProperty, "GlassFallbackBrush");
        }

        WindowBlur.ApplyRoundedRegion(this, CornerRadius);
    }

    private void OnRootMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ButtonState != MouseButtonState.Pressed)
        {
            return;
        }

        // Drop from Acrylic to lightweight BlurBehind while dragging to avoid Win10 Acrylic drag lag.
        WindowBlur.TryEnable(this, dragging: true);
        try
        {
            DragMove();
        }
        catch (InvalidOperationException)
        {
            // The button was released before the drag started.
        }
        finally
        {
            WindowBlur.TryEnable(this, dragging: false);
        }
    }

    private void OnWindowKeyDown(object sender, KeyEventArgs e)
    {
        // The hotkey recorder marks Esc as handled while recording, so this only closes otherwise.
        if (e.Key == Key.Escape)
        {
            e.Handled = true;
            Close();
        }
    }

    private void OnCloseClicked(object sender, RoutedEventArgs e) => Close();

    private void RefreshLanguages()
    {
        _vm.RefreshLanguages();
        PopulateLanguages();
    }

    private void PopulateLanguages()
    {
        var options = new List<PickerOption> { new(Strings.Settings_AutoLanguageFull, null) };
        options.AddRange(_vm.AvailableLanguages.Select(l => new PickerOption(l.DisplayName, l.Tag)));
        LanguagePicker.Options = options;
        LanguagePicker.SelectedValue = options.Any(o => Equals(o.Value, _vm.OcrLanguage)) ? _vm.OcrLanguage : null;
        NoLanguagesRow.Visibility = _vm.HasAnyOcrLanguage ? Visibility.Collapsed : Visibility.Visible;
    }

    private void OnAddLanguageClicked(object sender, RoutedEventArgs e)
    {
        try
        {
            Process.Start(new ProcessStartInfo("ms-settings:regionlanguage") { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            Log.Error("Failed to open language settings", ex);
        }
    }

    private void SelectTheme(AppThemeMode mode)
    {
        _suppressTheme = true;
        ThemeSystemOption.IsChecked = mode == AppThemeMode.System;
        ThemeLightOption.IsChecked = mode == AppThemeMode.Light;
        ThemeDarkOption.IsChecked = mode == AppThemeMode.Dark;
        _suppressTheme = false;
    }

    private void OnThemeOptionChecked(object sender, RoutedEventArgs e)
    {
        if (_suppressTheme)
        {
            return;
        }

        var mode = sender == ThemeLightOption ? AppThemeMode.Light
            : sender == ThemeDarkOption ? AppThemeMode.Dark
            : AppThemeMode.System;

        _vm.Theme = mode;
        _theme.Apply(mode);
    }

    private void SelectUiLanguage(string? tag)
    {
        var normalized = LocalizationService.NormalizeTag(tag);
        _suppressUiLanguage = true;
        UiLangAutoOption.IsChecked = normalized is null;
        UiLangEnOption.IsChecked = normalized == "en";
        UiLangRuOption.IsChecked = normalized == "ru";
        _suppressUiLanguage = false;
    }

    private void OnUiLanguageOptionChecked(object sender, RoutedEventArgs e)
    {
        if (_suppressUiLanguage)
        {
            return;
        }

        string? lang = sender == UiLangEnOption ? "en"
            : sender == UiLangRuOption ? "ru"
            : null;

        _vm.UiLanguage = lang;
        LocalizationService.Apply(lang);
        UiLanguageChanged?.Invoke(this, EventArgs.Empty);
    }

    private void OnHotkeyRecordingStarted(object? sender, EventArgs e)
    {
        // F7.4: temporarily unregister so the OS doesn't swallow the new combination.
        _pausedHotkey = _hotkeys.RegisteredHotkey;
        _hotkeys.Unregister();
    }

    private void OnHotkeyRecordingCancelled(object? sender, EventArgs e)
    {
        if (_pausedHotkey is { } previous)
        {
            _hotkeys.TryRegister(previous);
            _pausedHotkey = null;
        }
    }

    private void OnHotkeyChanged(object? sender, Hotkey hotkey)
    {
        _pausedHotkey = null;
        if (_hotkeys.TryRegister(hotkey))
        {
            _vm.PersistHotkey(hotkey);
            HotkeyBoxControl.ToolTip = null;
            HotkeyRegistered?.Invoke(this, hotkey);
            return;
        }

        // F2.4: occupied -> keep the old working combination.
        var previous = _vm.Hotkey;
        _hotkeys.TryRegister(previous);
        HotkeyBoxControl.Hotkey = previous;
        HotkeyBoxControl.ToolTip = Strings.Settings_HotkeyBusy;
        HotkeyBoxControl.ShowError(Strings.Hotkey_Busy);
    }

    private void OnResetHotkeyClicked(object sender, RoutedEventArgs e)
    {
        HotkeyBoxControl.Hotkey = Hotkey.Default;
        OnHotkeyChanged(this, Hotkey.Default);
    }
}
