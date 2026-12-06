using System.Windows;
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
        // which disables SetWindowCompositionAttribute blur AND sets CompositionTarget.BackgroundColor to
        // opaque white (#FFFFFFFF). Detach MainWindow during Apply so WPF-UI updates app-level resources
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
                WindowBlur.EnsureTransparentSurface(window);
            }
        }

        GlassPalette.Apply(theme == ApplicationTheme.Dark);
        Applied?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Raised after a theme has been applied.</summary>
    public event EventHandler? Applied;

    public bool IsDark => ApplicationThemeManager.GetAppTheme() == ApplicationTheme.Dark;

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
