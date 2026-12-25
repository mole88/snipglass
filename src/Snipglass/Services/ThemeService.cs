using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using Microsoft.Win32;
using Snipglass.Models;
using Wpf.Ui.Appearance;
using Wpf.Ui.Controls;

namespace Snipglass.Services;

public sealed class ThemeService : IDisposable
{
    private AppThemeMode _currentMode = AppThemeMode.System;
    private bool _disposed;

    public ThemeService()
    {
        SystemEvents.UserPreferenceChanged += OnUserPreferenceChanged;
    }

    public void Apply(AppThemeMode mode)
    {
        _currentMode = mode;

        var theme = mode switch
        {
            AppThemeMode.Light => ApplicationTheme.Light,
            AppThemeMode.Dark => ApplicationTheme.Dark,
            _ => ApplicationThemeManager.GetSystemTheme() is SystemTheme.Dark or SystemTheme.Glow
                ? ApplicationTheme.Dark
                : ApplicationTheme.Light
        };

        // WPF-UI's ApplicationThemeManager.Apply calls WindowBackdrop.RemoveBackdrop(Application.MainWindow),
        // which sets CompositionTarget.BackgroundColor to opaque white. Detach MainWindow so WPF-UI updates resources
        // (ContextMenu, ToolTip, ProgressRing) without corrupting any glass window's HWND surface.
        var app = Application.Current;
        var previousMain = app?.MainWindow;
        if (app is not null)
        {
            app.MainWindow = null;
        }

        try
        {
            ApplicationThemeManager.Apply(theme, WindowBackdropType.None, true);
        }
        finally
        {
            if (app is not null && previousMain is not null)
            {
                app.MainWindow = previousMain;
            }
        }

        if (app is not null)
        {
            foreach (Window window in app.Windows)
            {
                EnsureTransparentSurface(window);
            }
        }

        GlassPalette.Apply(theme == ApplicationTheme.Dark);
    }

    public bool IsDark => ApplicationThemeManager.GetAppTheme() == ApplicationTheme.Dark;

    internal static void EnsureTransparentSurface(Window window)
    {
        if (!window.AllowsTransparency)
        {
            return;
        }

        window.Background = Brushes.Transparent;
        var handle = new WindowInteropHelper(window).Handle;
        if (handle != IntPtr.Zero && HwndSource.FromHwnd(handle)?.CompositionTarget is { } target)
        {
            target.BackgroundColor = Colors.Transparent;
        }
    }

    private void OnUserPreferenceChanged(object sender, UserPreferenceChangedEventArgs e)
    {
        if (_disposed || _currentMode != AppThemeMode.System)
        {
            return;
        }

        if (e.Category is UserPreferenceCategory.General or UserPreferenceCategory.VisualStyle)
        {
            Application.Current?.Dispatcher.BeginInvoke(() =>
            {
                if (!_disposed && _currentMode == AppThemeMode.System)
                {
                    Apply(AppThemeMode.System);
                }
            });
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        SystemEvents.UserPreferenceChanged -= OnUserPreferenceChanged;
    }
}
