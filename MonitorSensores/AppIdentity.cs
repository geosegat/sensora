using System.Collections.Concurrent;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace MonitorSensores;

/// <summary>
/// Turns the way Windows names an app in its data usage (a program's path, or the family name of a Store app)
/// into the name and icon a person knows. Reads only the program's own file, on this PC.
/// </summary>
public sealed partial record AppIdentity(string Name, ImageSource? Icon)
{
    private static readonly ConcurrentDictionary<string, AppIdentity?> Cache = new(StringComparer.OrdinalIgnoreCase);

    // Folders that change with every update, like Discord's "app-1.0.9275".
    [GeneratedRegex(@"\\[^\\]*\d+\.\d+[^\\]*(?=\\)")]
    private static partial Regex VersionFolder();

    /// <summary>
    /// Finds the apps behind a list of ids. Old versions, whose files are already gone, take the name of the
    /// version that is still installed, so an app that updates often is a single line.
    /// </summary>
    public static Dictionary<string, AppIdentity> Resolve(IEnumerable<string> ids)
    {
        var found = new Dictionary<string, AppIdentity>(StringComparer.OrdinalIgnoreCase);
        var gone = new List<string>();
        var current = new Dictionary<string, AppIdentity>(StringComparer.OrdinalIgnoreCase);
        foreach (string id in ids.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            if (Cache.GetOrAdd(id, Read) is { } app)
            {
                found[id] = app;
                current.TryAdd(VersionFolder().Replace(id, @"\*"), app);
            }
            else gone.Add(id);
        }
        foreach (string id in gone)
            found[id] = current.GetValueOrDefault(VersionFolder().Replace(id, @"\*")) ?? new AppIdentity(NameFromId(id), null);
        return found;
    }

    /// <summary>The app of an id, or null when its file or package is no longer on this PC.</summary>
    private static AppIdentity? Read(string id)
    {
        if (id.Length == 0) return new(L.T("Não identificado pelo Windows"), null);
        if (id.Equals("System", StringComparison.OrdinalIgnoreCase)) return new(L.T("Windows (sistema)"), null);
        try
        {
            return id.Contains('\\') ? FromFile(id) : FromPackage(id);
        }
        catch
        {
            return null;   // no access, or a damaged file: the name comes from the id
        }
    }

    private static AppIdentity? FromFile(string id)
    {
        if (ToDrivePath(id) is not { } path || !File.Exists(path)) return null;
        string? name = FileVersionInfo.GetVersionInfo(path).FileDescription?.Trim();
        if (string.IsNullOrEmpty(name)) name = NameFromId(id);

        ImageSource? image = null;
        using (System.Drawing.Icon? icon = System.Drawing.Icon.ExtractAssociatedIcon(path))
            if (icon is not null)
                image = Imaging.CreateBitmapSourceFromHIcon(icon.Handle, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
        image?.Freeze();
        return new(name, image);
    }

    private static AppIdentity? FromPackage(string family)
    {
        var package = new Windows.Management.Deployment.PackageManager().FindPackagesForUser("", family).FirstOrDefault();
        if (package is null) return null;
        string name = package.DisplayName;
        if (string.IsNullOrWhiteSpace(name)) name = NameFromId(family);

        BitmapImage? image = null;
        if (package.Logo is { IsFile: true } logo && File.Exists(logo.LocalPath))
        {
            image = new BitmapImage();
            image.BeginInit();
            image.CacheOption = BitmapCacheOption.OnLoad;
            image.DecodePixelWidth = 32;
            image.UriSource = logo;
            image.EndInit();
            image.Freeze();
        }
        return new(name, image);
    }

    /// <summary>"…\patcher_cf.exe" → "Patcher_cf"; "SpotifyAB.SpotifyMusic_zpdnekdrzrea0" → "SpotifyMusic".</summary>
    private static string NameFromId(string id)
    {
        string name = id.Contains('\\')
            ? Path.GetFileNameWithoutExtension(id)
            : id.Split('_')[0].Split('.')[^1];
        return name.Length == 0 ? id : char.ToUpper(name[0], L.Culture) + name[1..];
    }

    /// <summary>"\device\harddiskvolume5\app.exe" → "C:\app.exe". Null for anything that isn't on a local drive.</summary>
    private static string? ToDrivePath(string devicePath)
    {
        foreach (DriveInfo drive in DriveInfo.GetDrives())
        {
            if (drive.DriveType is not (DriveType.Fixed or DriveType.Removable)) continue;
            string letter = drive.Name.TrimEnd('\\');
            var device = new StringBuilder(260);
            if (QueryDosDevice(letter, device, device.Capacity) == 0) continue;
            string prefix = device + "\\";
            if (devicePath.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) return letter + "\\" + devicePath[prefix.Length..];
        }
        return null;
    }

    /// <summary>The id Windows would use for a running program, or null when it has already closed.</summary>
    public static string? IdOf(uint pid)
    {
        if (pid is 0 or 4) return "System";
        IntPtr process = OpenProcess(0x1000, false, pid);   // PROCESS_QUERY_LIMITED_INFORMATION: name only
        if (process == IntPtr.Zero) return null;
        try
        {
            var text = new StringBuilder(1024);
            int length = text.Capacity;
            if (GetPackageFamilyName(process, ref length, text) == 0) return text.ToString();
            length = text.Capacity;
            return QueryFullProcessImageName(process, 1, text, ref length) ? text.ToString() : null;   // 1 = \Device\… form
        }
        finally { CloseHandle(process); }
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, EntryPoint = "QueryDosDeviceW")]
    private static extern int QueryDosDevice(string drive, StringBuilder device, int length);

    [DllImport("kernel32.dll")]
    private static extern IntPtr OpenProcess(uint access, bool inherit, uint pid);

    [DllImport("kernel32.dll")]
    private static extern bool CloseHandle(IntPtr handle);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetPackageFamilyName(IntPtr process, ref int length, StringBuilder name);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, EntryPoint = "QueryFullProcessImageNameW")]
    private static extern bool QueryFullProcessImageName(IntPtr process, uint flags, StringBuilder path, ref int length);
}
