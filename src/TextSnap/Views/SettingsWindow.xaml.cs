using System.Windows;
using System.Windows.Controls;
using TextSnap.Models;
using TextSnap.Resources;
using TextSnap.Services;
using TextSnap.ViewModels;

namespace TextSnap.Views;

public partial class SettingsWindow : Wpf.Ui.Controls.FluentWindow
{
    private readonly SettingsViewModel _vm;
    private readonly HotkeyService _hotkeys;
    private readonly ThemeService _theme;
    private bool _suppressLanguage;
    private bool _suppressTheme;
    private Hotkey? _pausedHotkey;

    public SettingsWindow(SettingsViewModel viewModel, HotkeyService hotkeys, ThemeService theme)
    {
        InitializeComponent();

        _vm = viewModel;
        _hotkeys = hotkeys;
        _theme = theme;
        DataContext = _vm;

        HotkeyBoxControl.Hotkey = _vm.Hotkey;
        HotkeyBoxControl.HotkeyChanged += OnHotkeyChanged;
        HotkeyBoxControl.RecordingStarted += OnHotkeyRecordingStarted;
        HotkeyBoxControl.RecordingCancelled += OnHotkeyRecordingCancelled;

        PopulateLanguages();
        PopulateThemes();

        if (!_vm.HasAnyOcrLanguage)
        {
            NoLanguagesText.Visibility = Visibility.Visible;
        }
    }

    private void PopulateLanguages()
    {
        _suppressLanguage = true;
        LanguageCombo.Items.Clear();
        LanguageCombo.Items.Add(new ComboBoxItem { Content = Strings.Settings_AutoLanguage, Tag = null });
        foreach (var language in _vm.AvailableLanguages)
        {
            LanguageCombo.Items.Add(new ComboBoxItem { Content = language.DisplayName, Tag = language.Tag });
        }

        LanguageCombo.SelectedItem = LanguageCombo.Items.OfType<ComboBoxItem>()
            .FirstOrDefault(i => Equals(i.Tag, _vm.OcrLanguage)) ?? LanguageCombo.Items[0];
        _suppressLanguage = false;
    }

    private void PopulateThemes()
    {
        _suppressTheme = true;
        ThemeCombo.Items.Clear();
        ThemeCombo.Items.Add(new ComboBoxItem { Content = Strings.Settings_ThemeSystem, Tag = AppThemeMode.System });
        ThemeCombo.Items.Add(new ComboBoxItem { Content = Strings.Settings_ThemeLight, Tag = AppThemeMode.Light });
        ThemeCombo.Items.Add(new ComboBoxItem { Content = Strings.Settings_ThemeDark, Tag = AppThemeMode.Dark });
        ThemeCombo.SelectedItem = ThemeCombo.Items.OfType<ComboBoxItem>()
            .FirstOrDefault(i => Equals(i.Tag, _vm.Theme)) ?? ThemeCombo.Items[0];
        _suppressTheme = false;
    }

    private void OnHotkeyRecordingStarted(object? sender, EventArgs e)
    {
        // F7.4: temporarily unregister so the OS doesn't swallow the new combination.
        _pausedHotkey = _hotkeys.RegisteredHotkey;
        _hotkeys.Unregister();
        HideHotkeyError();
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
            HideHotkeyError();
            HotkeyRegistered?.Invoke(this, hotkey);
        }
        else
        {
            // F2.4: occupied -> keep the old working combination.
            var previous = _vm.Hotkey;
            _hotkeys.TryRegister(previous);
            HotkeyBoxControl.Hotkey = previous;
            ShowHotkeyError();
        }
    }

    public event EventHandler<Hotkey>? HotkeyRegistered;

    private void OnResetHotkeyClicked(object sender, RoutedEventArgs e)
    {
        HotkeyBoxControl.Hotkey = Hotkey.Default;
        OnHotkeyChanged(this, Hotkey.Default);
    }

    private void ShowHotkeyError()
    {
        HotkeyErrorText.Text = Strings.Settings_HotkeyBusy;
        HotkeyErrorText.Visibility = Visibility.Visible;
    }

    private void HideHotkeyError() => HotkeyErrorText.Visibility = Visibility.Collapsed;

    private void OnLanguageChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_suppressLanguage || LanguageCombo.SelectedItem is not ComboBoxItem item)
        {
            return;
        }

        _vm.OcrLanguage = item.Tag as string;
    }

    private void OnThemeChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_suppressTheme || ThemeCombo.SelectedItem is not ComboBoxItem item || item.Tag is not AppThemeMode mode)
        {
            return;
        }

        _vm.Theme = mode;
        _theme.Apply(mode);
    }

    private void OnAddLanguageClicked(object sender, System.Windows.Input.MouseButtonEventArgs e) =>
        AddLanguageHint.Visibility = AddLanguageHint.Visibility == Visibility.Visible
            ? Visibility.Collapsed
            : Visibility.Visible;
}
