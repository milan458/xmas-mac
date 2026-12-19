using System.Text.Json;
using System.Text.Json.Serialization;

namespace SkyDrift;

/// What the user chose, kept in %APPDATA%\SkyDrift\settings.json. The Mac keeps the same choices in
/// UserDefaults (AppSettings.swift). Unknown or broken files fall back to the defaults.
internal sealed class Settings
{
    public bool enabled { get; set; } = true;
    /// 0...1.5, as on the Mac (SnowPreset.maxIntensity). 0.6 is the Mac's default.
    public double intensity { get; set; } = 0.6;
    public bool rain { get; set; }
    public bool showInScreenRecordings { get; set; } = true;
    public bool pauseInFullScreen { get; set; } = true;

    /// The tray's choices, with the Mac menu's names (MenuPanel.intensityName).
    public static readonly (string name, double intensity)[] amounts =
    {
        ("Light", 0.2), ("Steady", 0.45), ("Heavy", 0.6), ("Blizzard", 0.95),
    };

    static string folder => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "SkyDrift");
    static string file => Path.Combine(folder, "settings.json");

    static readonly JsonSerializerOptions options = new() { WriteIndented = true };

    public static Settings Load()
    {
        try
        {
            if (File.Exists(file))
                return JsonSerializer.Deserialize<Settings>(File.ReadAllText(file), options) ?? new Settings();
        }
        catch (Exception) { }
        return new Settings();
    }

    public void Save()
    {
        try
        {
            Directory.CreateDirectory(folder);
            File.WriteAllText(file, JsonSerializer.Serialize(this, options));
        }
        catch (Exception) { }
    }
}
