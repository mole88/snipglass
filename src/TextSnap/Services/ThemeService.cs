using System.Windows;
using TextSnap.Models;
using Wpf.Ui.Appearance;
using Wpf.Ui.Controls;

namespace TextSnap.Services;

public sealed class ThemeService
{
    public void Apply(AppThemeMode mode)
    {
        var theme = mode switch
        {
            AppThemeMode.Light => ApplicationTheme.Light,
            AppThemeMode.Dark => ApplicationTheme.Dark,
            _ => ApplicationThemeManager.GetSystemTheme() is SystemTheme.Dark or SystemTheme.Glow
                ? ApplicationTheme.Dark
                : ApplicationTheme.Light
        };

        ApplicationThemeManager.Apply(theme, WindowBackdropType.None, true);

        // Re-apply to already open windows so their resources switch immediately (F7.7).
        if (Application.Current is { } app)
        {
            foreach (Window window in app.Windows)
            {
                ApplicationThemeManager.Apply(window);
            }
        }
    }

    public bool IsDark => ApplicationThemeManager.GetAppTheme() == ApplicationTheme.Dark;
}
