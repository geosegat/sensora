using System.Diagnostics;
using System.IO;
using System.Security;
using System.Security.Principal;
using System.Windows;

namespace MonitorSensores;

public static class Appearance
{
#pragma warning disable WPF0001 // ThemeMode is marked experimental in WPF
    /// <summary>"System" follows Windows; "Light" and "Dark" force one.</summary>
    public static void ApplyTheme(string theme)
    {
        Application.Current.ThemeMode = theme switch
        {
            "Light" => ThemeMode.Light,
            "Dark" => ThemeMode.Dark,
            _ => ThemeMode.System,
        };
        bool dark = theme == "Dark" || (theme != "Light" && WindowsUsesDarkMode());
        // Section names and the side menu in Speccy's light blue; a deeper blue on light backgrounds.
        var brush = new System.Windows.Media.SolidColorBrush(dark
            ? System.Windows.Media.Color.FromRgb(0x74, 0xB8, 0xEA)
            : System.Windows.Media.Color.FromRgb(0x1A, 0x6B, 0xB0));
        brush.Freeze();
        var res = Application.Current.Resources;
        res["SectionBrush"] = brush;

        // Fluent's light theme is a near-white #F3F3F3 window with a white panel: too bright. Light mode gets
        // a soft grey window and a slightly lighter panel; dark keeps Fluent's own colours.
        foreach (var (key, color) in LightOverrides)
        {
            if (dark) res.Remove(key);
            else res[key] = Frozen(color);
        }
        // The "normal" temperature yellow is unreadable on a light panel; a darker gold there.
        // A new brush each time: WPF freezes brushes kept in the app's resources, so one can't be recoloured.
        HeatOk = Frozen(dark ? Color(0xE8, 0xC4, 0x10) : Color(0x9C, 0x7A, 0x00));
        res["HeatOkBrush"] = HeatOk;
    }

    /// <summary>The "normal" temperature colour for the current theme (also HeatOkBrush in the resources).</summary>
    public static System.Windows.Media.SolidColorBrush HeatOk { get; private set; } = Frozen(Color(0xE8, 0xC4, 0x10));

    private static readonly (string Key, System.Windows.Media.Color Color)[] LightOverrides =
    [
        ("WindowBackground", Color(0xDD, 0xE0, 0xE5)),
        ("ApplicationBackgroundBrush", Color(0xDD, 0xE0, 0xE5)),
        ("CardBackgroundFillColorDefaultBrush", Color(0xEA, 0xEC, 0xEF)),
        ("SolidBackgroundFillColorBaseBrush", Color(0xEA, 0xEC, 0xEF)),
    ];

    private static System.Windows.Media.Color Color(byte r, byte g, byte b) => System.Windows.Media.Color.FromRgb(r, g, b);

    private static System.Windows.Media.SolidColorBrush Frozen(System.Windows.Media.Color c)
    {
        var b = new System.Windows.Media.SolidColorBrush(c);
        b.Freeze();
        return b;
    }
#pragma warning restore WPF0001

    private static bool WindowsUsesDarkMode()
    {
        using var key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
        return key?.GetValue("AppsUseLightTheme") is int light && light == 0;
    }
}

/// <summary>
/// Start with Windows, through a Task Scheduler task that runs at sign-in with the highest rights, so the
/// administrator prompt doesn't show up every time. The task starts the app hidden in the tray.
/// </summary>
public static class Autostart
{
    private const string TaskName = "Sensora";

    public static bool IsOn()
    {
        var (code, _) = Schtasks($"/Query /TN \"{TaskName}\"");
        return code == 0;
    }

    /// <summary>Returns null on success, or the reason it failed.</summary>
    public static string? Set(bool on)
    {
        if (!on)
        {
            var (code, output) = Schtasks($"/Delete /TN \"{TaskName}\" /F");
            return code == 0 || !IsOn() ? null : output;
        }

        string xmlFile = Path.Combine(Path.GetTempPath(), "sensora-autostart.xml");
        File.WriteAllText(xmlFile, TaskXml(), System.Text.Encoding.Unicode);
        try
        {
            var (code, output) = Schtasks($"/Create /TN \"{TaskName}\" /XML \"{xmlFile}\" /F");
            return code == 0 ? null : output;
        }
        finally
        {
            File.Delete(xmlFile);
        }
    }

    /// <summary>
    /// The installed app lives in ...\Sensora\current\, which Velopack swaps on every update; the launcher one
    /// folder up always starts the current version.
    /// </summary>
    private static string LauncherPath()
    {
        string launcher = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "Sensora.exe"));
        return File.Exists(launcher) ? launcher : Environment.ProcessPath!;
    }

    private static string TaskXml()
    {
        string user = WindowsIdentity.GetCurrent().Name;
        string Esc(string s) => SecurityElement.Escape(s)!;
        return $"""
            <?xml version="1.0" encoding="UTF-16"?>
            <Task version="1.2" xmlns="http://schemas.microsoft.com/windows/2004/02/mit/task">
              <RegistrationInfo><Description>Opens Sensora in the tray when you sign in.</Description></RegistrationInfo>
              <Triggers>
                <LogonTrigger><Enabled>true</Enabled><UserId>{Esc(user)}</UserId><Delay>PT15S</Delay></LogonTrigger>
              </Triggers>
              <Principals>
                <Principal id="Author"><UserId>{Esc(user)}</UserId><LogonType>InteractiveToken</LogonType><RunLevel>HighestAvailable</RunLevel></Principal>
              </Principals>
              <Settings>
                <MultipleInstancesPolicy>IgnoreNew</MultipleInstancesPolicy>
                <DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries>
                <StopIfGoingOnBatteries>false</StopIfGoingOnBatteries>
                <ExecutionTimeLimit>PT0S</ExecutionTimeLimit>
                <AllowHardTerminate>true</AllowHardTerminate>
                <StartWhenAvailable>false</StartWhenAvailable>
                <Enabled>true</Enabled>
              </Settings>
              <Actions Context="Author">
                <Exec><Command>{Esc(LauncherPath())}</Command><Arguments>{Program.TrayArgument}</Arguments></Exec>
              </Actions>
            </Task>
            """;
    }

    private static (int Code, string Output) Schtasks(string arguments)
    {
        var start = new ProcessStartInfo("schtasks.exe", arguments)
        {
            UseShellExecute = false, CreateNoWindow = true,
            RedirectStandardOutput = true, RedirectStandardError = true,
        };
        using var p = Process.Start(start)!;
        string output = p.StandardOutput.ReadToEnd() + p.StandardError.ReadToEnd();
        p.WaitForExit(10000);
        return (p.ExitCode, output.Trim());
    }
}
