using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using LibreHardwareMonitor.Hardware;

namespace MonitorSensores;

public abstract class Observable : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;

    protected bool Set<T>(ref T field, T value, [CallerMemberName] string? name = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value)) return false;
        field = value;
        Notify(name);
        return true;
    }

    protected void Notify(string? name) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}

public enum HeatLevel { None, Ok, Warm, Hot }

/// <summary>Shared "value + bar + colour" state used by sensor rows, cards and summary items.</summary>
public abstract class Gauge : Observable
{
    private string _display = "—";
    public string Display { get => _display; set => Set(ref _display, value); }

    private double _bar;
    public double Bar { get => _bar; set { if (Set(ref _bar, value)) Notify(nameof(Fraction)); } }

    /// <summary>Bar as 0–1, for the meter square's fill height.</summary>
    public double Fraction => Math.Clamp(Bar / 100, 0, 1);

    private bool _hasBar;
    public bool HasBar { get => _hasBar; set => Set(ref _hasBar, value); }

    private HeatLevel _level;
    public HeatLevel Level { get => _level; set => Set(ref _level, value); }

    public void Apply(Reading r)
    {
        Display = r.Display;
        Bar = r.Bar ?? 0;
        HasBar = r.Bar is not null;
        Level = r.Level;
        if (r.Bar is double value) Record(value);
    }

    // ---- History for the graph that opens when the meter is clicked, like Speccy's ----

    /// <summary>About ten minutes at one reading per second.</summary>
    public const int HistoryLength = 600;

    private readonly Queue<double> _history = new();
    public IReadOnlyCollection<double> History => _history;

    /// <summary>Bumped on every new reading so the graph knows to redraw.</summary>
    private int _revision;
    public int Revision { get => _revision; private set => Set(ref _revision, value); }

    private bool _isGraphOpen;
    public bool IsGraphOpen { get => _isGraphOpen; set => Set(ref _isGraphOpen, value); }

    private void Record(double value)
    {
        _history.Enqueue(value);
        while (_history.Count > HistoryLength) _history.Dequeue();
        Revision++;
    }
}

public sealed record Reading(string Display, double? Bar, HeatLevel Level)
{
    public static readonly Reading Empty = new("—", null, HeatLevel.None);
}

public sealed class SensorRow(string key, string name) : Gauge
{
    public string Key { get; } = key;
    public string Name { get; } = name;
}

public sealed class HardwareCard(string key, string title, string subtitle) : Gauge
{
    public string Key { get; } = key;
    public string Title { get; } = L.T(title);
    public string Subtitle { get; } = subtitle;

    private string _caption = "";
    public string Caption { get => _caption; set => Set(ref _caption, value); }

    public ObservableCollection<SensorRow> Rows { get; } = [];
}

/// <summary>A section of the summary, like Speccy's: icon, name, and one line per device under it.</summary>
public sealed class SummarySection(string key, string category) : Observable
{
    public string Key { get; } = key;
    public string Glyph => Key;
    public string Category { get; } = L.T(category);
    public ObservableCollection<SummaryLine> Lines { get; } = [];

    public SummaryLine Add(string key, string text)
    {
        var line = new SummaryLine(key, text);
        line.Apply(new Reading("", null, HeatLevel.None));   // no reading until a sensor gives one
        Lines.Add(line);
        return line;
    }
}

/// <summary>One line of a summary section; the ones with a sensor show its temperature and meter.</summary>
public sealed class SummaryLine(string key, string text) : Gauge
{
    public string Key { get; } = key;
    public string Text { get; } = L.T(text);
}

public abstract class Page(string title, string glyph) : Observable
{
    public string Title { get; } = L.T(title);
    public string Glyph { get; } = glyph;
}

public sealed class SummaryPage(SystemInfo info) : Page("Resumo", "summary")
{
    public string OsName { get; } = info.OsName;
    public ObservableCollection<SummarySection> Sections { get; } = [];

    private string _uptime = "";
    public string Uptime { get => _uptime; set => Set(ref _uptime, value); }
}

public sealed class CategoryPage(string key, string title, string glyph, IReadOnlyList<InfoLine> info) : Page(title, glyph)
{
    public string Key { get; } = key;
    // Keep sub-section headers only when at least one line follows them.
    public IReadOnlyList<InfoLine> Info { get; } = info
        .Where((l, i) => l.IsHeader ? i + 1 < info.Count && !info[i + 1].IsHeader : !string.IsNullOrWhiteSpace(l.Value))
        .ToList();
    public bool HasInfo => Info.Count > 0;
    public ObservableCollection<HardwareCard> Cards { get; } = [];

    /// <summary>Only on the network page.</summary>
    public SpeedTest? Speed { get; init; }
    public bool HasSpeed => Speed is not null;
    /// <summary>Only on the network page.</summary>
    public AppUsage? Usage { get; init; }

    /// <summary>The lines split at each header into groups that open and close, like Speccy's tree.</summary>
    public IReadOnlyList<InfoGroup> Groups => _groups ??= InfoGroup.From(Info);
    private IReadOnlyList<InfoGroup>? _groups;
}

public sealed class InfoGroup(string title, IReadOnlyList<InfoLine> lines, bool expanded) : Observable
{
    // Long, repetitive groups start closed, like Speccy's "Slot #1" or "Driver".
    private static readonly string[] StartClosed = ["Slot ", "Instruções suportadas", "Slots PCI Express", "Dispositivos da placa", "Partições"];

    public string Title { get; } = title;
    public bool HasTitle => Title.Length > 0;
    public IReadOnlyList<InfoLine> Lines { get; } = lines;

    private bool _isExpanded = expanded;
    public bool IsExpanded { get => _isExpanded; set => Set(ref _isExpanded, value); }

    public static IReadOnlyList<InfoGroup> From(IReadOnlyList<InfoLine> info)
    {
        var groups = new List<InfoGroup>();
        string title = "";
        var lines = new List<InfoLine>();
        void Flush()
        {
            if (lines.Count > 0)
                groups.Add(new InfoGroup(title, lines.ToList(), !StartClosed.Any(s => title.StartsWith(L.T(s), StringComparison.Ordinal))));
            lines.Clear();
        }
        foreach (var line in info)
        {
            if (line.IsHeader) { Flush(); title = line.Label; }
            else lines.Add(line);
        }
        Flush();
        return groups;
    }
}

/// <summary>Decides what each piece of hardware shows and how values are labelled and coloured.</summary>
public static partial class Presentation
{
    private static CultureInfo PtBr => L.Culture;

    [GeneratedRegex(@"^CPU Core #\d+$")]
    private static partial Regex PerCoreName();

    /// <summary>Which page a piece of hardware belongs to, or null to hide it.</summary>
    public static string? CategoryOf(HardwareReading hw) => hw.Type switch
    {
        HardwareType.Cpu => "cpu",
        HardwareType.GpuNvidia or HardwareType.GpuAmd or HardwareType.GpuIntel => "gpu",
        HardwareType.Memory when hw.Name == "Total Memory" => "ram",
        HardwareType.SuperIO => "board",
        HardwareType.Storage => "disk",
        HardwareType.Battery => "battery",
        _ => null, // virtual memory, per-stick entries and the bare motherboard node have no useful sensors
    };

    /// <summary>Drops noise: empty values, per-thread loads, unplugged fan headers, bogus probes.</summary>
    public static bool Show(HardwareReading hw, SensorReading s, bool detailed)
    {
        if (s.Value is not float v) return false;

        if (!detailed && hw.Type == HardwareType.Cpu && PerCoreName().IsMatch(s.Name)
            && s.Type is SensorType.Temperature or SensorType.Clock)
            return false;

        return s.Type switch
        {
            // Unlabelled Super I/O inputs ("Temperature #N") are often unconnected pins that float:
            // on this board #3 reads ~8 °C and #4 ~89 °C at idle. Keep only plausible ones.
            SensorType.Temperature when hw.Type == HardwareType.SuperIO && s.Name.StartsWith("Temperature #")
                => v is >= 15 and <= 80,
            SensorType.Temperature => v is > 1 and < 115 && !s.Name.Contains("Distance to TjMax"),
            SensorType.Fan => v > 0,
            SensorType.Power => v > 0.05f && hw.Type is not (HardwareType.Storage or HardwareType.Memory),
            SensorType.Clock => !s.Name.Contains("Bus Speed"),
            SensorType.Load => !s.Name.Contains("Thread") && !s.Name.StartsWith("D3D")
                               && s.Name is not ("GPU Bus" or "GPU Power" or "GPU Board Power" or "Read Activity" or "Write Activity"),
            _ => false,
        };
    }

    public static IEnumerable<(string Key, string Name, Reading Reading)> Rows(HardwareReading hw, bool detailed)
    {
        if (hw.Type == HardwareType.Battery)
        {
            foreach (var row in Battery.Rows(hw)) yield return row;
            yield break;
        }

        if (hw.Type == HardwareType.Cpu && !detailed)
        {
            var clocks = hw.Sensors.Where(s => s.Type == SensorType.Clock && PerCoreName().IsMatch(s.Name) && s.Value is > 0)
                                   .Select(s => s.Value!.Value).ToList();
            if (clocks.Count > 0)
                yield return ("cpu-clock-avg", L.T("Clock médio dos núcleos"), ReadingFor(hw.Type, SensorType.Clock, clocks.Average()));
        }

        foreach (SensorReading s in hw.Sensors.Where(s => Show(hw, s, detailed)).OrderBy(s => s.Type))
            yield return (s.Key, Translate(s.Name), ReadingFor(hw.Type, s.Type, s.Value!.Value));
    }

    /// <summary>The headline on a card: its main temperature, or nothing when it has none.</summary>
    public static (Reading Reading, string Caption) Headline(HardwareReading hw)
    {
        string[] preferred = hw.Type switch
        {
            HardwareType.Cpu => ["CPU Package", "Core Max"],
            HardwareType.SuperIO => ["CPU Core"],
            _ => ["GPU Core", "Temperature"],
        };

        SensorReading? temp = preferred
            .Select(n => hw.Sensors.FirstOrDefault(s => s.Type == SensorType.Temperature && s.Name == n && Show(hw, s, true)))
            .FirstOrDefault(s => s is not null)
            ?? hw.Sensors.FirstOrDefault(s => s.Type == SensorType.Temperature && Show(hw, s, true));

        if (temp?.Value is float t)
            return (ReadingFor(hw.Type, SensorType.Temperature, t), Translate(temp.Name));

        // Only temperatures are shown on the summary; usage would read like a temperature.
        return (new Reading("", null, HeatLevel.None), "");
    }

    public static Reading ReadingFor(HardwareType hw, SensorType type, float v) => type switch
    {
        SensorType.Temperature => new(L.Temp(v), Math.Clamp(v, 0, 100), HeatFor(hw, v)),
        SensorType.Load => new($"{v.ToString("0", PtBr)} %", null, HeatLevel.None),
        SensorType.Clock => new($"{v.ToString("0", PtBr)} MHz", null, HeatLevel.None),
        SensorType.Fan => new($"{v.ToString("0", PtBr)} RPM", null, HeatLevel.None),
        SensorType.Power => new($"{v.ToString("0.0", PtBr)} W", null, HeatLevel.None),
        _ => new(v.ToString("0.##", PtBr), null, HeatLevel.None),
    };

    private static HeatLevel HeatFor(HardwareType type, float celsius)
    {
        // Disks run cooler than chips, so they get their own thresholds.
        (float warm, float hot) = type == HardwareType.Storage ? (50f, 60f) : (75f, 90f);
        return celsius >= hot ? HeatLevel.Hot : celsius >= warm ? HeatLevel.Warm : HeatLevel.Ok;
    }

    // Sensor names come in English from the sensor library; only Portuguese needs them translated.
    private static string Translate(string name) => L.English ? name : name switch
    {
        "CPU Package" => "Pacote da CPU",
        "Core Max" => "Núcleo mais quente",
        "Core Average" => "Média dos núcleos",
        "CPU Total" => "Uso total",
        "CPU Core Max" => "Núcleo mais usado",
        "GPU Core" => "Núcleo da GPU",
        "GPU Hot Spot" => "Ponto mais quente",
        "GPU Memory" => "Memória da GPU",
        "GPU Memory Controller" => "Controlador de memória",
        "GPU Video Engine" => "Decodificação de vídeo",
        "GPU Package" => "Consumo da placa",
        "GPU Fan" => "Ventoinha da GPU",
        "CPU Cores" => "Consumo dos núcleos",
        "CPU Memory" => "Consumo da memória",
        "CPU Platform" => "Consumo da plataforma",
        "Memory" => "Memória em uso",
        "Temperature" => "Temperatura",
        "Used Space" => "Espaço usado",
        "Total Activity" => "Atividade do disco",
        "CPU Core" => "Soquete da CPU",
        _ when name.StartsWith("Temperature #") => name.Replace("Temperature", "Sensor"),
        _ when name.StartsWith("Fan #") => name.Replace("Fan", "Ventoinha"),
        _ when name.StartsWith("CPU Core #") => name.Replace("CPU Core", "Núcleo"),
        _ => name,
    };
}
