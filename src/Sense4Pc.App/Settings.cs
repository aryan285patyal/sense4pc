using System.Text.Json;

namespace Sense4Pc.App;

/// <summary>The user's App settings, kept as JSON in the per-user config folder (<c>~/.config/sense-4-pc</c> on Linux).</summary>
internal sealed record Settings
{
    /// <summary>Whether haptics take the controller's audio device for themselves.</summary>
    public bool ExclusiveHaptics { get; init; }

    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web) { WriteIndented = true };

    private static string FilePath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData, Environment.SpecialFolderOption.DoNotVerify),
        "sense-4-pc", "settings.json");

    /// <summary>Loads the settings, or the defaults if there are none. Throws if the file can't be read.</summary>
    public static Settings Load() =>
        File.Exists(FilePath)
            ? JsonSerializer.Deserialize<Settings>(File.ReadAllText(FilePath), Options) ?? new Settings()
            : new Settings();

    public void Save()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
        File.WriteAllText(FilePath, JsonSerializer.Serialize(this, Options));
    }
}
