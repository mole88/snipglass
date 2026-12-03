using System.Windows;
using System.Windows.Threading;
using TextSnap.Models;
using TextSnap.Resources;
using TextSnap.Services;
using TextSnap.Tray;

namespace TextSnap;

public partial class App : Application
{
    private SingleInstance? _singleInstance;
    private TrayIconHost? _tray;
    private HotkeyService? _hotkeys;
    private AppController? _controller;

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

        DispatcherUnhandledException += (_, args) =>
        {
            Log.Error("Dispatcher unhandled exception", args.Exception);
            args.Handled = true;
        };

        _singleInstance = new SingleInstance();
        if (!_singleInstance.IsFirstInstance)
        {
            _singleInstance.SignalFirstInstance();
            Shutdown();
            return;
        }

        _singleInstance.ListenForActivation(() => Dispatcher.BeginInvoke(DispatcherPriority.Normal,
            () => _tray?.ShowNotification("TextSnap", "Настройки")));

        _tray = new TrayIconHost();
        _tray.ExitRequested += Shutdown;
        _tray.ToolTip = string.Format(Strings.TrayToolTipFormat, Hotkey.Default);

        _hotkeys = new HotkeyService();
        _controller = new AppController(new WindowsOcrService());
        _hotkeys.HotkeyPressed += (_, _) => _controller.StartCapture();
        _tray.CaptureRequested += () => _controller.StartCapture(fromTrayMenu: true);
        if (!_hotkeys.TryRegister(Hotkey.Default))
        {
            _tray.ShowNotification(Strings.AppName, $"Сочетание {Hotkey.Default} занято другой программой.");
        }

#if DEBUG
        if (e.Args.Contains("--capture"))
        {
            Dispatcher.BeginInvoke(DispatcherPriority.Background, () => _controller.StartCapture());
        }
#endif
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
