using System.Windows;
using System.Windows.Threading;
using Snipglass.Models;
using Snipglass.Resources;
using Snipglass.Services;
using Snipglass.Tray;
using Snipglass.ViewModels;
using Snipglass.Views;

namespace Snipglass;

public partial class App : Application
{
    private SingleInstance? _singleInstance;
    private TrayIconHost? _tray;
    private HotkeyService? _hotkeys;
    private SettingsService? _settings;
    private LocalOcrService? _ocr;
    private AppController? _controller;
    private AutostartService? _autostart;
    private ThemeService? _theme;
    private UpdateService? _updates;
    private SettingsWindow? _settingsWindow;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        ShutdownMode = ShutdownMode.OnExplicitShutdown;

        AppDomain.CurrentDomain.UnhandledException += (_, args) =>
            Log.Error("AppDomain unhandled exception", args.ExceptionObject as Exception);

        TaskScheduler.UnobservedTaskException += (_, args) =>
        {
            Log.Error("Unobserved task exception", args.Exception);
            args.SetObserved();
        };

        DispatcherUnhandledException += HandleDispatcherException;

        _singleInstance = new SingleInstance();
        if (!_singleInstance.IsFirstInstance)
        {
            _singleInstance.SignalFirstInstance();
            Shutdown();
            return;
        }

        _singleInstance.ListenForActivation(() => Dispatcher.BeginInvoke(DispatcherPriority.Normal, OpenSettings));

        _settings = new SettingsService();
        var isFirstRun = !_settings.Exists;
        _settings.Load();
        _settings.SaveDefaultsIfMissing();

        LocalizationService.Apply(LocalizationService.ParseCliOverride(e.Args) ?? _settings.Settings.UiLanguage);

        _theme = new ThemeService();
        GlassPalette.SetTransparency(_settings.Settings.GlassTransparency);
        _theme.Apply(_settings.Settings.Theme);

        _autostart = new AutostartService();
        _autostart.RefreshIfEnabled();

        _tray = new TrayIconHost();
        _tray.ExitRequested += Shutdown;
        _tray.SettingsRequested += OpenSettings;

        _ocr = new LocalOcrService();
        _ocr.StartBackgroundWarmup(_settings.Settings.OcrLanguage);

        _hotkeys = new HotkeyService();
        _controller = new AppController(_tray, _ocr, _settings);

        _hotkeys.HotkeyPressed += (_, _) => _controller.StartCapture();
        _tray.CaptureRequested += () => _controller.StartCapture(fromTrayMenu: true);
        _tray.LastResultRequested += () => _controller.ShowLastResult();

        var hotkey = Hotkey.TryParse(_settings.Settings.Hotkey) ?? Hotkey.Default;
        _tray.HotkeyText = hotkey.ToString();
        _tray.ToolTip = string.Format(Strings.TrayToolTipFormat, hotkey);
        if (!_hotkeys.TryRegister(hotkey))
        {
            _tray.ShowNotification(Strings.AppName, Strings.HotkeyBusyNotification(hotkey.ToString()));
        }

        _updates = new UpdateService();
        _updates.UpdateReady += version => Dispatcher.BeginInvoke(() =>
        {
            if (_tray is not null)
            {
                _tray.PendingUpdateVersion = version;
            }
        });
        _tray.UpdateRestartRequested += () => _updates?.ApplyAndRestart();
        _updates.StartBackgroundChecks();

        PowerThrottling.EnableEfficiency();

        if (isFirstRun)
        {
            HandleFirstRun(hotkey);
        }

#if DEBUG
        if (e.Args.Contains("--capture"))
        {
            Dispatcher.BeginInvoke(DispatcherPriority.Background, () => _controller.StartCapture());
        }
#endif
    }

    private void HandleDispatcherException(object? sender, DispatcherUnhandledExceptionEventArgs e)
    {
        Log.Error("Dispatcher unhandled exception", e.Exception);
        e.Handled = true;
    }

    private void HandleFirstRun(Hotkey hotkey)
    {
        Dispatcher.BeginInvoke(DispatcherPriority.Background, () =>
        {
            _tray?.ShowNotification(Strings.AppName, Strings.FirstRunNotification(hotkey.ToString()));

            if (_ocr is not null && !_ocr.GetAvailableLanguages().Any())
            {
                OpenSettings();
            }
        });
    }

    private void OpenSettings() => OpenSettingsAt(position: null);

    private void OpenSettingsAt(Point? position)
    {
        if (_settings is null || _hotkeys is null || _theme is null || _autostart is null || _ocr is null)
        {
            return;
        }

        if (_settingsWindow is { IsVisible: true } existing)
        {
            existing.Activate();
            return;
        }

        var viewModel = new SettingsViewModel(_settings, _ocr, _autostart);
        var window = new SettingsWindow(viewModel, _hotkeys, _theme);
        if (position is { } pos)
        {
            window.WindowStartupLocation = WindowStartupLocation.Manual;
            window.Left = pos.X;
            window.Top = pos.Y;
        }

        window.HotkeyRegistered += (_, hk) =>
        {
            if (_tray is not null)
            {
                _tray.HotkeyText = hk.ToString();
                _tray.ToolTip = string.Format(Strings.TrayToolTipFormat, hk);
            }
        };
        window.UiLanguageChanged += (_, _) => ReopenSettingsAfterLanguageChange(window);
        window.Closed += (_, _) =>
        {
            if (ReferenceEquals(_settingsWindow, window))
            {
                _settingsWindow = null;
            }
        };
        _settingsWindow = window;
        window.Show();
        window.Activate();
    }

    private void ReopenSettingsAfterLanguageChange(SettingsWindow current)
    {
        if (_tray is not null)
        {
            var activeHotkey = _hotkeys?.RegisteredHotkey
                ?? Hotkey.TryParse(_settings?.Settings.Hotkey)
                ?? Hotkey.Default;
            _tray.ToolTip = string.Format(Strings.TrayToolTipFormat, activeHotkey);
        }

        var pos = new Point(current.Left, current.Top);
        if (ReferenceEquals(_settingsWindow, current))
        {
            _settingsWindow = null;
        }

        current.Close();
        OpenSettingsAt(pos);
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _updates?.ApplyOnExitIfPending();
        _updates?.Dispose();
        _controller?.Dispose();
        _ocr?.Dispose();
        _hotkeys?.Dispose();
        _theme?.Dispose();
        _tray?.Dispose();
        _singleInstance?.Dispose();
        base.OnExit(e);
    }
}
