using System.IO;
using System.Text.Json;
using Snipglass.Models;

namespace Snipglass.Services;

public sealed class SettingsService
{
    private static readonly JsonSerializerOptions Options = new() { WriteIndented = true };

    private readonly string _directory;
    private readonly string _path;

    public SettingsService()
    {
        _directory = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Snipglass");
        _path = Path.Combine(_directory, "settings.json");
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
