using System.Windows;
using TextSnap.Models;
using Wpf.Ui.Appearance;
using Wpf.Ui.Controls;

namespace TextSnap.Services;

public sealed class ThemeService
{
    public void Apply(AppThemeMode mode)
    {
        switch (mode)
        {
            case AppThemeMode.Light:
                ApplicationThemeManager.Apply(ApplicationTheme.Light, WindowBackdropType.Mica, true);
                break;
            case AppThemeMode.Dark:
                ApplicationThemeManager.Apply(ApplicationTheme.Dark, WindowBackdropType.Mica, true);
                break;
            default:
                ApplicationThemeManager.ApplySystemTheme(true);
                break;
        }
    }

    public bool IsDark =>
        ApplicationThemeManager.GetAppTheme() == ApplicationTheme.Dark;
}
