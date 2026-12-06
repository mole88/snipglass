using System.Drawing;
using System.Windows;
using System.Windows.Controls;
using H.NotifyIcon;
using Snipglass.Resources;
using Wpf.Ui.Controls;
using MenuItem = System.Windows.Controls.MenuItem;

namespace Snipglass.Tray;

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
        // The icon only opens a menu that is already assigned, and TrayContextMenuOpen fires after
        // opening. So build the menu up front and refresh it in the preview event, before it is shown.
        _icon.PreviewTrayContextMenuOpen += (_, _) => RebuildMenu();
        _icon.Icon = _currentIcon = TrayIconFactory.Create();
        RebuildMenu();
        _icon.ForceCreate(enablesEfficiencyMode: false);
    }

    public event Action? CaptureRequested;
    public event Action? LastResultRequested;
    public event Action? SettingsRequested;
    public event Action? UpdateRestartRequested;
    public event Action? ExitRequested;

    public bool LastResultAvailable { get; set; }

    public string HotkeyText { get; set; } = string.Empty;

    public string? PendingUpdateVersion { get; set; }

    public string ToolTip
    {
        set => _icon.ToolTipText = value;
    }

    public void ShowNotification(string title, string message) =>
        _icon.ShowNotification(title, message, sound: false);

    private void RebuildMenu()
    {
        var menu = new ContextMenu();

        var captureItem = CreateItem(Strings.Menu_Capture, () => CaptureRequested?.Invoke(), SymbolRegular.Crop20);
        captureItem.FontWeight = FontWeights.SemiBold;
        if (!string.IsNullOrWhiteSpace(HotkeyText))
        {
            captureItem.InputGestureText = HotkeyText;
        }

        menu.Items.Add(captureItem);
        menu.Items.Add(CreateItem(Strings.Menu_LastResult, () => LastResultRequested?.Invoke(), SymbolRegular.History20,
            enabled: LastResultAvailable));
        menu.Items.Add(new Separator());
        menu.Items.Add(CreateItem(Strings.Menu_Settings, () => SettingsRequested?.Invoke(), SymbolRegular.Settings20));
        menu.Items.Add(new Separator());
        if (!string.IsNullOrWhiteSpace(PendingUpdateVersion))
        {
            menu.Items.Add(CreateItem(Strings.MenuUpdateReady(PendingUpdateVersion),
                () => UpdateRestartRequested?.Invoke(), SymbolRegular.ArrowSync20));
            menu.Items.Add(new Separator());
        }

        menu.Items.Add(CreateItem(Strings.Menu_Exit, () => ExitRequested?.Invoke(), SymbolRegular.SignOut20));
        _icon.ContextMenu = menu;
    }

    // Handlers are looked up when clicked, so a menu built before subscription still works.
    private static MenuItem CreateItem(string header, Action action, SymbolRegular symbol, bool enabled = true) =>
        new()
        {
            Header = header,
            IsEnabled = enabled,
            Command = new DelegateCommand(action),
            Icon = new SymbolIcon(symbol) { FontSize = 16 }
        };

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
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
