using System.Globalization;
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
    public string Language { get; set; } = SystemLanguage;   // "pt" or "en"
    public string Theme { get; set; } = "System";       // "System", "Light" or "Dark"
    public int RefreshSeconds { get; set; } = 1;
    public bool StartWithWindows { get; set; }
    /// <summary>True once starting with Windows was turned on by default, so whoever turns it off stays off.</summary>
    public bool AutostartDefaulted { get; set; }

    public bool WidgetOn { get; set; }
    public bool WidgetOnTop { get; set; } = true;
    public List<string> WidgetItems { get; set; } = ["cpu-temp", "gpu-temp", "cpu-load", "ram-load"];
    public double? WidgetLeft { get; set; }
    public double? WidgetTop { get; set; }
    /// <summary>Game mode: see-through, no header, and clicks go to the game below.</summary>
    public bool WidgetGameMode { get; set; }
    /// <summary>In game mode, show plain lines of text like MSI Afterburner's instead of the card.</summary>
    public bool WidgetGameLines { get; set; } = true;
    /// <summary>How solid the card behind the values is, in %: 90, 60, 30 or 0.</summary>
    public int WidgetBackground { get; set; } = 90;
    /// <summary>Turns the widget on and off from anywhere, also inside a game; "" = no shortcut.</summary>
    public string WidgetHotkey { get; set; } = Hotkey.Default;

    /// <summary>Notify when the processor or graphics card reaches this many °C; 0 = off.</summary>
    public int AlertCelsius { get; set; } = 90;

    /// <summary>Measure the games while they are open and show a summary when they close.</summary>
    public bool MatchSummaries { get; set; } = true;

    /// <summary>Take part in the anonymous usage count; null = never changed, which counts. False = the user turned it off.</summary>
    public bool? CountUsage { get; set; }
    /// <summary>The day of the last signal, so each PC counts once a day. Stays on this PC.</summary>
    public DateTime? LastCounted { get; set; }

    /// <summary>The version whose news was last shown, so each update shows them once.</summary>
    public string? LastVersion { get; set; }

    /// <summary>Until the user chooses: Portuguese on a Windows in Portuguese, English on any other.</summary>
    private static string SystemLanguage => CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "pt" ? "pt" : "en";

    /// <summary>False on the very first start, when there were no saved options yet.</summary>
    public static bool HadFile { get; private set; }

    public static Settings Current { get; private set; } = new();

    private static string FilePath =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Sensora", "settings.json");

    private static readonly JsonSerializerOptions Json = new() { WriteIndented = true };

    public static void Load()
    {
        try
        {
            HadFile = File.Exists(FilePath);
            if (HadFile)
                Current = JsonSerializer.Deserialize<Settings>(File.ReadAllText(FilePath), Json) ?? new();
        }
        catch
        {
            Current = new(); // unreadable file: start from the defaults
        }
        if (Current.Language is not ("pt" or "en")) Current.Language = SystemLanguage;
        if (Current.RefreshSeconds is not (1 or 2 or 5)) Current.RefreshSeconds = 1;
        if (Current.WidgetBackground is not (90 or 60 or 30 or 0)) Current.WidgetBackground = 90;
        if (!Hotkey.IsValid(Current.WidgetHotkey ??= "")) Current.WidgetHotkey = Hotkey.Default;
        if (Current.AlertCelsius is not (0 or 80 or 85 or 90 or 95)) Current.AlertCelsius = 90;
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
