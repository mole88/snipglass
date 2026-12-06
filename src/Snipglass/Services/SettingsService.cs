using System.IO;
using System.Text.Json;
using Snipglass.Models;

namespace Snipglass.Services;

public sealed class SettingsService
{
    private static readonly JsonSerializerOptions Options = new() { WriteIndented = true };

    private readonly string _directory;
    private readonly string _path;
    private readonly string? _legacyPath;

    public SettingsService()
        : this(
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Snipglass"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "TextSnap"))
    {
    }

    internal SettingsService(string directory, string? legacyDirectory = null)
    {
        _directory = directory;
        _path = Path.Combine(directory, "settings.json");
        _legacyPath = string.IsNullOrWhiteSpace(legacyDirectory)
            ? null
            : Path.Combine(legacyDirectory, "settings.json");
        MigrateLegacyIfNeeded();
    }

    public AppSettings Settings { get; private set; } = new();

    public bool Exists => File.Exists(_path);

    public void Load()
    {
        try
        {
            if (!File.Exists(_path))
            {
                Settings = new AppSettings();
                return;
            }

            var json = File.ReadAllText(_path);
            Settings = JsonSerializer.Deserialize<AppSettings>(json, Options) ?? new AppSettings();
        }
        catch (Exception ex)
        {
            Log.Error("Failed to load settings", ex);
            Settings = new AppSettings();
        }
    }

    public void Update(Action<AppSettings> mutate)
    {
        mutate(Settings);
        Save();
    }

    public void SaveDefaultsIfMissing()
    {
        if (!File.Exists(_path))
        {
            Save();
        }
    }

    private void MigrateLegacyIfNeeded()
    {
        if (string.IsNullOrWhiteSpace(_legacyPath) || File.Exists(_path) || !File.Exists(_legacyPath))
        {
            return;
        }

        try
        {
            Directory.CreateDirectory(_directory);
            File.Copy(_legacyPath, _path, overwrite: false);
        }
        catch (Exception ex)
        {
            Log.Error("Failed to migrate legacy settings", ex);
        }
    }

    private void Save()
    {
        try
        {
            Directory.CreateDirectory(_directory);
            var temp = _path + ".tmp";
            File.WriteAllText(temp, JsonSerializer.Serialize(Settings, Options));
            File.Move(temp, _path, overwrite: true);
        }
        catch (Exception ex)
        {
            Log.Error("Failed to save settings", ex);
        }
    }
}
