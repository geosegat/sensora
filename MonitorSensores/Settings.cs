using System.IO;
using System.Text.Json;

namespace MonitorSensores;

public enum TempUnit { Celsius, Fahrenheit }

/// <summary>
/// The user's choices from the Options page. Kept in %AppData%\Sensora\settings.json, outside the install
/// folder, so updates and reinstalls keep them.
/// </summary>
public sealed class Settings
{
    public TempUnit Unit { get; set; } = TempUnit.Celsius;
    public string Language { get; set; } = "pt";        // "pt" or "en"
    public string Theme { get; set; } = "System";       // "System", "Light" or "Dark"
    public int RefreshSeconds { get; set; } = 1;
    public bool StartWithWindows { get; set; }

    public bool WidgetOn { get; set; }
    public bool WidgetOnTop { get; set; } = true;
    public List<string> WidgetItems { get; set; } = ["cpu-temp", "gpu-temp", "cpu-load", "ram-load"];
    public double? WidgetLeft { get; set; }
    public double? WidgetTop { get; set; }

    public static Settings Current { get; private set; } = new();

    private static string FilePath =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Sensora", "settings.json");

    private static readonly JsonSerializerOptions Json = new() { WriteIndented = true };

    public static void Load()
    {
        try
        {
            if (File.Exists(FilePath))
                Current = JsonSerializer.Deserialize<Settings>(File.ReadAllText(FilePath), Json) ?? new();
        }
        catch
        {
            Current = new(); // unreadable file: start from the defaults
        }
        if (Current.Language is not ("pt" or "en")) Current.Language = "pt";
        if (Current.RefreshSeconds is not (1 or 2 or 5)) Current.RefreshSeconds = 1;
    }

    public static void Save()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
            File.WriteAllText(FilePath, JsonSerializer.Serialize(Current, Json));
        }
        catch
        {
            // Not being able to save the options must never break the app.
        }
    }
}
