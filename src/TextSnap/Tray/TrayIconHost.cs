using System.Drawing;
using System.Windows;
using System.Windows.Controls;
using H.NotifyIcon;
using Microsoft.Win32;
using TextSnap.Resources;

namespace TextSnap.Tray;

public sealed class TrayIconHost : IDisposable
{
    private readonly TaskbarIcon _icon;
    private Icon? _currentIcon;
    private bool _disposed;

    public TrayIconHost()
    {
        _icon = new TaskbarIcon
        {
            NoLeftClickDelay = true,
            ToolTipText = Strings.AppName
        };
        _icon.TrayLeftMouseUp += (_, _) => CaptureRequested?.Invoke();
        _icon.TrayContextMenuOpen += (_, _) => RebuildMenu();
        _icon.Icon = _currentIcon = TrayIconFactory.Create(TrayIconFactory.IsLightTaskbar());
        _icon.ForceCreate(enablesEfficiencyMode: false);
        SystemEvents.UserPreferenceChanged += OnUserPreferenceChanged;
    }

    public event Action? CaptureRequested;
    public event Action? LastResultRequested;
    public event Action? SettingsRequested;
    public event Action? ExitRequested;

    public bool LastResultAvailable { get; set; }

    public string ToolTip
    {
        set => _icon.ToolTipText = value;
    }

    public void ShowNotification(string title, string message) =>
        _icon.ShowNotification(title, message, sound: false);

    private void OnUserPreferenceChanged(object sender, UserPreferenceChangedEventArgs e)
    {
        if (e.Category is UserPreferenceCategory.General or UserPreferenceCategory.VisualStyle)
        {
            RefreshIconTheme();
        }
    }

    public void RefreshIconTheme()
    {
        if (_disposed)
        {
            return;
        }

        _icon.Icon = TrayIconFactory.Create(TrayIconFactory.IsLightTaskbar());
    }

    private void RebuildMenu()
    {
        var menu = new ContextMenu();
        menu.Items.Add(CreateItem(Strings.Menu_Capture, CaptureRequested));
        menu.Items.Add(CreateItem(Strings.Menu_LastResult, LastResultRequested, enabled: LastResultAvailable));
        menu.Items.Add(new Separator());
        menu.Items.Add(CreateItem(Strings.Menu_Settings, SettingsRequested));
        menu.Items.Add(new Separator());
        menu.Items.Add(CreateItem(Strings.Menu_Exit, ExitRequested));
        _icon.ContextMenu = menu;
    }

    private static MenuItem CreateItem(string header, Action? action, bool enabled = true) =>
        new()
        {
            Header = header,
            IsEnabled = enabled && action is not null,
            Command = action is null ? null : new DelegateCommand(action)
        };

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        SystemEvents.UserPreferenceChanged -= OnUserPreferenceChanged;
        _icon.Dispose();
        _currentIcon?.Dispose();
        _currentIcon = null;
    }

    private sealed class DelegateCommand(Action action) : System.Windows.Input.ICommand
    {
        public event EventHandler? CanExecuteChanged
        {
            add { }
            remove { }
        }

        public bool CanExecute(object? parameter) => true;

        public void Execute(object? parameter) => action();
    }
}
