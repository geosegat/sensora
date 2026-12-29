using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace MonitorSensores;

/// <summary>A moment of a match, for the charts: seconds played so far, FPS and temperatures in °C.</summary>
public sealed record MatchPoint(double At, double? Fps, double? Cpu, double? Gpu);

/// <summary>What is shown when a game closes. Temperatures in °C; only the time with the game in front counts.</summary>
public sealed record MatchSummary
{
    public string Game { get; init; } = "";
    public DateTime Start { get; init; }
    public double Seconds { get; init; }
    /// <summary>Null without administrator rights, when the frames can't be counted.</summary>
    public double? AverageFps { get; init; }
    /// <summary>1 in every 100 frames was slower than this.</summary>
    public double? LowFps { get; init; }
    public double? CpuMax { get; init; }
    public double? GpuMax { get; init; }
    /// <summary>The limit of the temperature alert at the time, and how long either part spent at or above it.</summary>
    public int Limit { get; init; }
    public double SecondsOver { get; init; }
    public string Pc { get; init; } = "";
    public List<MatchPoint> Points { get; init; } = [];

    /// <summary>"Hades · 23/12 21:40", for the list of matches.</summary>
    [JsonIgnore]
    public string ListText => $"{Game} · {Start.ToString(L.English ? "MMM d, h:mm tt" : "dd/MM HH:mm", L.Culture)}";

    /// <summary>"Passou 12 min acima de 90 °C", or that it never got there.</summary>
    [JsonIgnore]
    public string LimitText => CpuMax is null && GpuMax is null
        ? (L.English ? "No temperatures were read" : "Nenhuma temperatura foi lida")
        : SecondsOver >= 1
            ? (L.English ? $"{L.Duration(SecondsOver)} at {L.Temp(Limit)} or more" : $"Passou {L.Duration(SecondsOver)} em {L.Temp(Limit)} ou mais")
            : (L.English ? $"Never reached {L.Temp(Limit)}" : $"Não chegou em {L.Temp(Limit)} nenhuma vez");
}

/// <summary>Tells whether the program in front is a game, only by looking at its window and where it is installed.</summary>
public static partial class GameFinder
{
    public sealed record Game(uint Pid, string Exe, bool IsSure);

    // Folders where the stores put their games.
    private static readonly string[] GameFolders =
    [
        @"\steamapps\common\", @"\epic games\", @"\riot games\", @"\xboxgames\", @"\gog games\", @"\gog galaxy\games\", @"\ea games\",
        @"\origin games\", @"\ubisoft game launcher\games\", @"\rockstar games\", @"\battle.net games\", @"\roblox\versions\",
        @"\.minecraft\", @"\minecraft launcher\runtime\", @"\microsoft.4297127d64ec6_",   // Minecraft: its folder, its launcher's Java, the Store's
    ];

    // Store windows and helpers that live in the same folders (and that Windows sometimes calls games).
    private static readonly string[] NotGames =
        ["launcher", "riotclient", "riot client", "leagueclient", "crash", "setup", "install", "updater", "wallpaper", "steamwebhelper", "vrmonitor", "vrdashboard"];

    // Full screen, but not a game. Everything else in full screen that keeps drawing is taken as one.
    private static readonly string[] OtherFullScreen =
    [
        "chrome", "msedge", "firefox", "brave", "opera", "opera_gx", "vivaldi", "arc", "browser", "vlc", "mpc-hc", "mpc-hc64", "mpc-be", "mpc-be64",
        "mpv", "potplayer", "potplayermini64", "kmplayer", "wmplayer", "microsoft.media.player", "video.ui", "stremio", "stremio-shell-ng", "plex", "kodi", "netflix", "spotify",
        "powerpnt", "winword", "excel", "acrobat", "acrord32", "photos", "mstsc", "anydesk", "teamviewer", "parsecd", "moonlight", "vmconnect", "vmware",
        "virtualboxvm", "explorer", "applicationframehost", "searchhost", "lockapp", "logonui", "screenclippinghost", "snippingtool", "obs64", "obs32",
        "code", "devenv", "windowsterminal", "discord", "teams", "ms-teams", "zoom", "whatsapp", "telegram",
    ];

    // What each program was found to be. Looked at again after a minute: Windows only lists a new game once it has been open.
    private static readonly Dictionary<string, (bool? IsGame, DateTime At)> Seen = [];

    /// <summary>
    /// The game in front, or null. Only sure when a store installed it: full screen is a guess, and Windows' own list
    /// also has things like the settings program of a gaming mouse.
    /// </summary>
    public static Game? InFront()
    {
        IntPtr window = GetForegroundWindow();
        GetWindowThreadProcessId(window, out uint pid);
        if (pid == 0 || pid == Environment.ProcessId) return null;

        if (PathOf(pid) is not { } exe) return null;
        if (!Seen.TryGetValue(exe, out var seen) || DateTime.Now - seen.At > TimeSpan.FromMinutes(1))
        {
            if (Seen.Count > 100) Seen.Clear();
            Seen[exe] = seen = (Classify(exe, KnownToWindows()), DateTime.Now);
        }
        return seen.IsGame ?? IsFullScreen(window) ? new Game(pid, exe, IsInGameFolder(exe)) : null;
    }

    /// <summary>True: a game. False: surely not. Null: a game only if it is in full screen.</summary>
    public static bool? Classify(string exe, IReadOnlySet<string> knownToWindows)
    {
        string path = exe.ToLowerInvariant(), name = Path.GetFileNameWithoutExtension(path);
        if (NotGames.Any(n => name.Contains(n)) || OtherFullScreen.Contains(name)) return false;
        if (knownToWindows.Contains(path) || IsInGameFolder(exe)) return true;
        return path.StartsWith(Environment.GetFolderPath(Environment.SpecialFolder.Windows).ToLowerInvariant() + @"\") ? false : null;
    }

    public static bool IsInGameFolder(string exe) => GameFolders.Any(exe.ToLowerInvariant().Contains);

    /// <summary>The games Windows itself recognised on this PC (the Game Bar's list), as lower-case paths.</summary>
    private static HashSet<string> KnownToWindows()
    {
        var known = new HashSet<string>();
        try
        {
            using var games = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"System\GameConfigStore\Children");
            foreach (string id in games?.GetSubKeyNames() ?? [])
            {
                using var game = games!.OpenSubKey(id);
                if (game?.GetValue("MatchedExeFullPath") is string exe) known.Add(exe.ToLowerInvariant());
            }
        }
        catch (Exception e) when (e is System.Security.SecurityException or UnauthorizedAccessException or IOException) { }
        return known;
    }

    private static bool IsFullScreen(IntPtr window)
    {
        var info = new MONITORINFO { Size = Marshal.SizeOf<MONITORINFO>() };
        return GetWindowRect(window, out RECT w) && GetMonitorInfo(MonitorFromWindow(window, 2), ref info)
            && w.Left <= info.Monitor.Left && w.Top <= info.Monitor.Top && w.Right >= info.Monitor.Right && w.Bottom >= info.Monitor.Bottom;
    }

    /// <summary>Whether the program still has a window, minimised or not.</summary>
    public static bool HasWindow(uint pid)
    {
        bool found = false;
        EnumWindows((window, _) =>
        {
            GetWindowThreadProcessId(window, out uint owner);
            found = owner == pid && IsWindowVisible(window);
            return !found;
        }, IntPtr.Zero);
        return found;
    }

    public static bool IsRunning(uint pid)
    {
        try { using var p = Process.GetProcessById((int)pid); return true; }
        catch (ArgumentException) { return false; }
    }

    /// <summary>Where a program is installed, or null when Windows doesn't tell.</summary>
    public static string? PathOf(uint pid)
    {
        IntPtr process = OpenProcess(0x1000, false, pid);   // only asks for its name and path
        if (process == IntPtr.Zero) return null;
        try
        {
            var path = new StringBuilder(1024);
            int size = path.Capacity;
            return QueryFullProcessImageName(process, 0, path, ref size) ? path.ToString() : null;
        }
        finally { CloseHandle(process); }
    }

    /// <summary>The game's name: its window title, else the name written in the program, else the file name.</summary>
    public static string NameOf(string title, string exe)
    {
        string name = Clean(title);
        if (name.Length == 0)
        {
            try { name = Clean(FileVersionInfo.GetVersionInfo(exe).ProductName ?? ""); }
            catch (IOException) { }
        }
        if (name.Length == 0) name = Path.GetFileNameWithoutExtension(exe);
        return name.Length > 40 ? name[..39].TrimEnd() + "…" : name;
    }

    /// <summary>"League of Legends (TM) Client" → "League of Legends".</summary>
    private static string Clean(string name)
    {
        name = Marks().Replace(name, " ");
        name = Regex.Replace(name, @"\s+", " ").Trim();
        return name.EndsWith(" Client", StringComparison.Ordinal) ? name[..^7] : name;
    }

    /// <summary>"13th Gen Intel(R) Core(TM) i7-1355U" → "Intel Core i7-1355U", so it fits on the picture.</summary>
    public static string ShortPart(string name) =>
        Regex.Replace(Regex.Replace(Marks().Replace(name, " "), @"^\d+(st|nd|rd|th) Gen | CPU @.*| \d+-Core Processor| Processor$", ""), @"\s+", " ").Trim();

    [GeneratedRegex(@"\((TM|R|C)\)|[™®©]|\p{C}", RegexOptions.IgnoreCase)]
    private static partial Regex Marks();

    public static string FrontTitle()
    {
        var title = new StringBuilder(256);
        GetWindowText(GetForegroundWindow(), title, title.Capacity);
        return title.ToString();
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct RECT { public int Left, Top, Right, Bottom; }

    [StructLayout(LayoutKind.Sequential)]
    private struct MONITORINFO { public int Size; public RECT Monitor, Work; public uint Flags; }

    private delegate bool EnumWindowsCallback(IntPtr window, IntPtr data);

    [DllImport("user32.dll")] private static extern bool EnumWindows(EnumWindowsCallback callback, IntPtr data);
    [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr hwnd);
    [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr hwnd, out uint pid);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetWindowText(IntPtr hwnd, StringBuilder text, int size);
    [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr hwnd, out RECT rect);
    [DllImport("user32.dll")] private static extern IntPtr MonitorFromWindow(IntPtr hwnd, uint flags);
    [DllImport("user32.dll", EntryPoint = "GetMonitorInfoW")] private static extern bool GetMonitorInfo(IntPtr monitor, ref MONITORINFO info);
    [DllImport("kernel32.dll")] private static extern IntPtr OpenProcess(uint access, bool inherit, uint pid);
    [DllImport("kernel32.dll")] private static extern bool CloseHandle(IntPtr handle);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    private static extern bool QueryFullProcessImageName(IntPtr process, uint flags, StringBuilder path, ref int size);
}

/// <summary>One game being played: adds up the readings while its window is in front.</summary>
public sealed class MatchRecording(string exe, bool isSure, DateTime start)
{
    /// <summary>Shorter than this is opening and closing a game, not a match.</summary>
    public const double MinSeconds = 60;
    /// <summary>Enough for a summary when the person asks for it before closing the game.</summary>
    public const double MinSecondsAsked = 10;
    private const int MaxPoints = 480;

    public FrameStats Frames { get; } = new();
    public double Seconds { get; private set; }
    /// <summary>How long the game has been without any window.</summary>
    public double WithoutWindow { get; set; }
    public string Name => GameFinder.NameOf(_title, exe);
    /// <summary>A guess has to have been drawing most of the time.</summary>
    public bool LooksLikeGame => isSure || Seconds > 0 && _drawing >= Seconds * 0.7;

    private readonly List<MatchPoint> _points = [];
    private string _title = "";
    private double? _cpuMax, _gpuMax;
    private double _over, _drawing;

    /// <summary>A reading with the game in front, <paramref name="seconds"/> after the one before.</summary>
    public void Add(double seconds, double? fps, double? cpu, double? gpu, int limit, string title)
    {
        Seconds += seconds;
        _cpuMax = Max(_cpuMax, cpu);
        _gpuMax = Max(_gpuMax, gpu);
        if (Max(cpu, gpu) >= limit) _over += seconds;
        if (fps >= 15) _drawing += seconds;
        // The title of the first moments can be of an opening screen.
        if (Seconds <= 60 && title.Trim().Length > 0) _title = title;

        // Points all cover the same number of readings; when there are too many, each two become one that covers both,
        // so a long match stays small and its chart evenly drawn.
        var reading = new MatchPoint(Seconds, fps, cpu, gpu);
        if (_inLast == 0 || _inLast == _perPoint) { _points.Add(reading); _inLast = 1; }
        else _points[^1] = Join(_points[^1], _inLast++, reading, 1);
        if (_points.Count < MaxPoints || _inLast < _perPoint) return;
        for (int i = 0; i < MaxPoints / 2; i++) _points[i] = Join(_points[2 * i], 1, _points[2 * i + 1], 1);
        _points.RemoveRange(MaxPoints / 2, MaxPoints / 2);
        _inLast = _perPoint *= 2;
    }

    private int _perPoint = 1, _inLast;

    /// <summary>Two points as one: average FPS, by how many readings each has, and the highest temperatures.</summary>
    private static MatchPoint Join(MatchPoint a, int countA, MatchPoint b, int countB) => new(b.At,
        a.Fps is double x && b.Fps is double y ? (x * countA + y * countB) / (countA + countB) : a.Fps ?? b.Fps, Max(a.Cpu, b.Cpu), Max(a.Gpu, b.Gpu));

    private static double? Max(double? a, double? b) => a is null ? b : b is null ? a : Math.Max(a.Value, b.Value);

    /// <summary>The summary, or null when it was too short or didn't look like a game after all.</summary>
    public MatchSummary? Finish(int limit, string pc, bool asked = false)
    {
        if (Seconds < (asked ? MinSecondsAsked : MinSeconds) || !LooksLikeGame) return null;
        var fps = Frames.Result();
        return new MatchSummary
        {
            Game = Name, Start = start, Seconds = Seconds,
            AverageFps = Round(fps?.Average), LowFps = Round(fps?.Low), CpuMax = Round(_cpuMax), GpuMax = Round(_gpuMax),
            Limit = limit, SecondsOver = Math.Round(_over), Pc = pc,
            Points = _points.Select(p => new MatchPoint(Math.Round(p.At), Round(p.Fps), Round(p.Cpu), Round(p.Gpu))).ToList(),
        };
    }

    private static double? Round(double? v) => v is double d ? Math.Round(d, 1) : null;
}

/// <summary>The "Partidas" page: the last matches, each as the same picture that can be sent to friends.</summary>
public sealed class MatchesPage : Page
{
    private const int Keep = 30;
    private readonly string _file;

    public ObservableCollection<MatchSummary> Matches { get; } = [];

    public MatchesPage(string? file = null) : base("Partidas", "matches")
    {
        _file = file ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Sensora", "matches.json");
        try
        {
            if (File.Exists(_file))
                foreach (var m in JsonSerializer.Deserialize<List<MatchSummary>>(File.ReadAllText(_file)) ?? []) Matches.Add(m);
        }
        catch (Exception e) when (e is JsonException or IOException or UnauthorizedAccessException) { }   // unreadable: start again
        _selected = Matches.FirstOrDefault();
    }

    private MatchSummary? _selected;
    public MatchSummary? Selected
    {
        get => _selected;
        set { if (Set(ref _selected, value)) { Notify(nameof(HasMatch)); Notify(nameof(IsEmpty)); } }
    }
    public bool HasMatch => Selected is not null;
    public bool IsEmpty => Selected is null;
    public bool IsOff => !Settings.Current.MatchSummaries;
    /// <summary>For when the option is turned on or off in the menu.</summary>
    public void OptionChanged() => Notify(nameof(IsOff));

    private string _live = "";
    /// <summary>The game that is open now, with the time measured so far; empty when there is none.</summary>
    public string Live { get => _live; private set { if (Set(ref _live, value)) Notify(nameof(IsLive)); } }
    public bool IsLive => Live.Length > 0;
    private bool _canFinish;
    public bool CanFinish { get => _canFinish; private set => Set(ref _canFinish, value); }

    public void ShowLive(MatchRecording? game)
    {
        CanFinish = game?.Seconds >= MatchRecording.MinSecondsAsked;
        Live = game is null ? ""
            : L.English ? $"{game.Name} is open · {L.Duration(game.Seconds)} played so far"
            : $"{game.Name} está aberto · {L.Duration(game.Seconds)} de jogo até agora";
    }

    private string _note = "";
    /// <summary>"Copiado…", under the picture; gone when another match is chosen.</summary>
    public string Note { get => _note; set => Set(ref _note, value); }

    public void Add(MatchSummary match)
    {
        Matches.Insert(0, match);
        while (Matches.Count > Keep) Matches.RemoveAt(Matches.Count - 1);
        Selected = match;
        Note = "";
        Save();
    }

    public void DeleteSelected()
    {
        if (Selected is not { } match) return;
        int at = Matches.IndexOf(match);
        Matches.Remove(match);
        Selected = Matches.Count == 0 ? null : Matches[Math.Min(at, Matches.Count - 1)];
        Note = "";
        Save();
    }

    private void Save()
    {
        try
        {
            if (Matches.Count == 0) { File.Delete(_file); return; }
            Directory.CreateDirectory(Path.GetDirectoryName(_file)!);
            File.WriteAllText(_file, JsonSerializer.Serialize(Matches));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }   // the summary is still on screen
    }
}

/// <summary>Follows the games that are open, one recording each, and hands over a summary when one closes.</summary>
public sealed class MatchWatcher(string pc)
{
    private readonly Dictionary<uint, MatchRecording> _open = [];
    private DateTime _last = DateTime.MinValue;
    private uint _lastInFront;

    public event Action<MatchSummary>? Finished;

    /// <summary>The game played last, while it is still open (in front, behind other windows or minimised).</summary>
    public MatchRecording? Current => _open.TryGetValue(_lastInFront, out MatchRecording? game) && game.LooksLikeGame ? game : null;

    /// <summary>True while a game is open: only then the frames need to be counted.</summary>
    public bool IsRecording => _open.Count > 0;

    /// <summary>Called on every reading. <paramref name="meter"/> gives the frame counter, starting it if needed.</summary>
    public void Tick(IReadOnlyDictionary<string, double> values, int limit, Func<FpsMeter> meter)
    {
        DateTime now = DateTime.Now;
        double seconds = _last == DateTime.MinValue ? 0 : Math.Clamp((now - _last).TotalSeconds, 0, 10);   // the PC may have slept
        _last = now;

        GameFinder.Game? front = GameFinder.InFront();
        foreach (var (pid, game) in _open.ToList())
        {
            // Some games close their window but leave the program running, some for good: that is closed too.
            game.WithoutWindow = pid == front?.Pid || GameFinder.HasWindow(pid) ? 0 : game.WithoutWindow + seconds;
            if (game.WithoutWindow >= 5 || !GameFinder.IsRunning(pid)) Close(pid, limit, meter());
        }

        if (front is not null && !_open.ContainsKey(front.Pid))
        {
            _open[front.Pid] = new MatchRecording(front.Exe, front.IsSure, now);
            meter().Follow(front.Pid, _open[front.Pid].Frames);
            seconds = 0;
        }
        foreach (var (pid, game) in _open) game.Frames.Counting = pid == front?.Pid;
        if (front is null) return;
        _lastInFront = front.Pid;
        if (seconds == 0) return;

        double? Value(string key) => values.TryGetValue(key, out double v) ? v : null;
        _open[front.Pid].Add(seconds, meter().Read(), Value("cpu-temp"), Value("gpu-temp"), limit, GameFinder.FrontTitle());
    }

    private void Close(uint pid, int limit, FpsMeter? meter)
    {
        if (Remove(pid, meter).Finish(limit, pc) is { } summary) Finished?.Invoke(summary);
    }

    /// <summary>The summary of the current game without waiting for it to close. Playing on starts a new one.</summary>
    public MatchSummary? FinishNow(int limit, FpsMeter? meter) =>
        Current is { Seconds: >= MatchRecording.MinSecondsAsked } ? Remove(_lastInFront, meter).Finish(limit, pc, asked: true) : null;

    private MatchRecording Remove(uint pid, FpsMeter? meter)
    {
        MatchRecording game = _open[pid];
        _open.Remove(pid);
        meter?.Unfollow(pid);
        return game;
    }

    /// <summary>When the Sensora closes, or the option is turned off, with a game still open.</summary>
    public void CloseAll(int limit, FpsMeter? meter)
    {
        foreach (uint pid in _open.Keys.ToList()) Close(pid, limit, meter);
    }
}
