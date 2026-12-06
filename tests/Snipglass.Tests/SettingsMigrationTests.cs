using System.IO;
using System.Text.Json;
using Snipglass.Models;
using Snipglass.Services;

namespace Snipglass.Tests;

public sealed class SettingsMigrationTests : IDisposable
{
    private readonly string _tempRoot = Path.Combine(
        Path.GetTempPath(),
        "SnipglassSettingsMigrationTests_" + Guid.NewGuid().ToString("N"));

    [Fact]
    public void Migrates_legacy_settings_when_new_settings_missing()
    {
        var newDir = Path.Combine(_tempRoot, "Snipglass");
        var legacyDir = Path.Combine(_tempRoot, "TextSnap");
        Directory.CreateDirectory(legacyDir);

        var legacySettings = new AppSettings
        {
            Hotkey = "Ctrl+Alt+S",
            Theme = AppThemeMode.Dark,
            GlassTransparency = 0.25
        };
        File.WriteAllText(
            Path.Combine(legacyDir, "settings.json"),
            JsonSerializer.Serialize(legacySettings));

        var service = new SettingsService(newDir, legacyDir);

        Assert.True(service.Exists);
        Assert.True(File.Exists(Path.Combine(newDir, "settings.json")));

        service.Load();
        Assert.Equal("Ctrl+Alt+S", service.Settings.Hotkey);
        Assert.Equal(AppThemeMode.Dark, service.Settings.Theme);
        Assert.Equal(0.25, service.Settings.GlassTransparency);
    }

    [Fact]
    public void Does_not_overwrite_existing_settings_with_legacy()
    {
        var newDir = Path.Combine(_tempRoot, "Snipglass");
        var legacyDir = Path.Combine(_tempRoot, "TextSnap");
        Directory.CreateDirectory(newDir);
        Directory.CreateDirectory(legacyDir);

        var currentSettings = new AppSettings
        {
            Hotkey = "Win+Alt+C",
            Theme = AppThemeMode.Light
        };
        var legacySettings = new AppSettings
        {
            Hotkey = "Ctrl+Shift+T",
            Theme = AppThemeMode.Dark
        };

        File.WriteAllText(
            Path.Combine(newDir, "settings.json"),
            JsonSerializer.Serialize(currentSettings));
        File.WriteAllText(
            Path.Combine(legacyDir, "settings.json"),
            JsonSerializer.Serialize(legacySettings));

        var service = new SettingsService(newDir, legacyDir);

        Assert.True(service.Exists);

        service.Load();
        Assert.Equal("Win+Alt+C", service.Settings.Hotkey);
        Assert.Equal(AppThemeMode.Light, service.Settings.Theme);
    }

    [Fact]
    public void Uses_defaults_when_neither_new_nor_legacy_settings_exist()
    {
        var newDir = Path.Combine(_tempRoot, "Snipglass");
        var legacyDir = Path.Combine(_tempRoot, "TextSnap");

        var service = new SettingsService(newDir, legacyDir);

        Assert.False(service.Exists);
        Assert.False(File.Exists(Path.Combine(newDir, "settings.json")));

        service.Load();
        var defaults = new AppSettings();
        Assert.Equal(defaults.Hotkey, service.Settings.Hotkey);
        Assert.Equal(defaults.Theme, service.Settings.Theme);
        Assert.Equal(defaults.GlassTransparency, service.Settings.GlassTransparency);
    }

    public void Dispose()
    {
        try
        {
            if (Directory.Exists(_tempRoot))
            {
                Directory.Delete(_tempRoot, recursive: true);
            }
        }
        catch
        {
            // Best-effort cleanup of isolated temp directory.
        }
    }
}
