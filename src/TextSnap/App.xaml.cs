using System.Windows;
using System.Windows.Threading;
using TextSnap.Models;
using TextSnap.Resources;
using TextSnap.Services;
using TextSnap.Tray;
using TextSnap.ViewModels;
using TextSnap.Views;

namespace TextSnap;

public partial class App : Application
{
    private SingleInstance? _singleInstance;
    private TrayIconHost? _tray;
    private HotkeyService? _hotkeys;
    private SettingsService? _settings;
    private AppController? _controller;
    private AutostartService? _autostart;
    private ThemeService? _theme;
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

        _theme = new ThemeService();
        _theme.Apply(_settings.Settings.Theme);

        _autostart = new AutostartService();
        _autostart.RefreshIfEnabled();

        _tray = new TrayIconHost();
        _tray.ExitRequested += Shutdown;
        _tray.SettingsRequested += OpenSettings;

        _hotkeys = new HotkeyService();
        _controller = new AppController(_tray, new WindowsOcrService(), _settings);

        _hotkeys.HotkeyPressed += (_, _) => _controller.StartCapture();
        _tray.CaptureRequested += () => _controller.StartCapture(fromTrayMenu: true);
        _tray.LastResultRequested += () => _controller.ShowLastResult();

        var hotkey = Hotkey.TryParse(_settings.Settings.Hotkey) ?? Hotkey.Default;
        _tray.ToolTip = string.Format(Strings.TrayToolTipFormat, hotkey);
        if (!_hotkeys.TryRegister(hotkey))
        {
            _tray.ShowNotification(Strings.AppName, $"Сочетание {hotkey} занято другой программой.");
        }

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

            if (!new WindowsOcrService().GetAvailableLanguages().Any())
            {
                OpenSettings();
            }
        });
    }

    private void OpenSettings()
    {
        if (_settings is null || _hotkeys is null || _theme is null || _autostart is null)
        {
            return;
        }

        if (_settingsWindow is { IsVisible: true } existing)
        {
            existing.Activate();
            return;
        }

        var viewModel = new SettingsViewModel(_settings, new WindowsOcrService(), _autostart);
        var window = new SettingsWindow(viewModel, _hotkeys, _theme);
        window.HotkeyRegistered += (_, hk) => _tray!.ToolTip = string.Format(Strings.TrayToolTipFormat, hk);
        window.Closed += (_, _) => _settingsWindow = null;
        _settingsWindow = window;
        window.Show();
        window.Activate();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _controller?.Dispose();
        _hotkeys?.Dispose();
        _tray?.Dispose();
        _singleInstance?.Dispose();
        base.OnExit(e);
    }
}
