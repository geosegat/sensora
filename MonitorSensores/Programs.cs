using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace MonitorSensores;

/// <summary>What one program uses now, all its processes together: % of the processor, % of the graphics card, bytes of memory.</summary>
public sealed record ProgramUse(string File, uint Pid, int Processes, double Cpu, double Gpu, long Memory);

/// <summary>
/// Asks Windows what each program is using, with the same sources as the Task Manager. Every reading compares with
/// the one before, so the first only gives the memory. Only runs while the Programs page is on screen.
/// </summary>
public sealed class ProgramMeter : IDisposable
{
    private readonly Dictionary<(uint Pid, long Created), long> _cpuTimes = [];
    private long _lastTime;
    private IntPtr _query, _gpuCounter;
    private int _bufferSize = 512 * 1024;

    public ProgramMeter()
    {
        if (PdhOpenQuery(null, IntPtr.Zero, out _query) != 0) { _query = IntPtr.Zero; return; }
        if (PdhAddEnglishCounter(_query, @"\GPU Engine(*)\Utilization Percentage", IntPtr.Zero, out _gpuCounter) != 0) _gpuCounter = IntPtr.Zero;
        PdhCollectQueryData(_query);
    }

    /// <summary>% of the whole graphics card in the last reading.</summary>
    public double GpuTotal { get; private set; }

    /// <summary>All programs, or null on the first call, when there is nothing to compare with yet.</summary>
    public IReadOnlyList<ProgramUse>? Read()
    {
        Dictionary<uint, double> gpu = ReadGpu();
        long now = Stopwatch.GetTimestamp();
        double elapsed = _lastTime == 0 ? 0 : Stopwatch.GetElapsedTime(_lastTime, now).TotalSeconds;
        _lastTime = now;

        var programs = new Dictionary<string, ProgramUse>(StringComparer.OrdinalIgnoreCase);
        var times = new Dictionary<(uint, long), long>();
        foreach (var (pid, name, created, time, memory) in Processes())
        {
            times[(pid, created)] = time;
            double cpu = elapsed > 0 && _cpuTimes.TryGetValue((pid, created), out long before)
                ? Math.Max(0, (time - before) / 1e7 / elapsed / Environment.ProcessorCount * 100) : 0;
            double g = gpu.GetValueOrDefault(pid);
            programs[name] = programs.TryGetValue(name, out ProgramUse? p)
                ? p with { Processes = p.Processes + 1, Cpu = p.Cpu + cpu, Gpu = p.Gpu + g, Memory = p.Memory + memory }
                : new ProgramUse(name, pid, 1, cpu, g, memory);
        }
        _cpuTimes.Clear();
        foreach (var (key, time) in times) _cpuTimes[key] = time;
        return elapsed > 0 ? programs.Values.Select(p => p with { Cpu = Math.Min(100, p.Cpu), Gpu = Math.Min(100, p.Gpu) }).ToList() : null;
    }

    /// <summary>One call to Windows gives every process, the protected ones included, without opening any of them.</summary>
    private List<(uint Pid, string Name, long Created, long Time, long Memory)> Processes()
    {
        var list = new List<(uint, string, long, long, long)>();
        IntPtr buffer = Marshal.AllocHGlobal(_bufferSize);
        try
        {
            int status;
            while ((status = NtQuerySystemInformation(5, buffer, _bufferSize, out int needed)) == unchecked((int)0xC0000004))   // too small
            {
                Marshal.FreeHGlobal(buffer);
                _bufferSize = Math.Max(needed, _bufferSize) + 64 * 1024;
                buffer = Marshal.AllocHGlobal(_bufferSize);
            }
            if (status != 0) return list;

            // SYSTEM_PROCESS_INFORMATION, 64-bit offsets.
            for (IntPtr p = buffer; ;)
            {
                uint pid = (uint)Marshal.ReadInt64(p, 80);
                if (pid != 0)   // 0 is the idle time
                {
                    int length = (ushort)Marshal.ReadInt16(p, 56);
                    string name = length > 0 ? Marshal.PtrToStringUni(Marshal.ReadIntPtr(p, 64), length / 2) : "System";
                    list.Add((pid, name, Marshal.ReadInt64(p, 32), Marshal.ReadInt64(p, 40) + Marshal.ReadInt64(p, 48), Marshal.ReadInt64(p, 8)));
                }
                int next = Marshal.ReadInt32(p);
                if (next == 0) return list;
                p += next;
            }
        }
        finally { Marshal.FreeHGlobal(buffer); }
    }

    /// <summary>
    /// % of the graphics card by process. Each part of the card (3D, video, copy…) is counted apart; like the
    /// Task Manager, the busiest one is what counts.
    /// </summary>
    private Dictionary<uint, double> ReadGpu()
    {
        var result = new Dictionary<uint, double>();
        if (_gpuCounter == IntPtr.Zero || PdhCollectQueryData(_query) != 0) return result;
        int size = 0;
        const uint asDouble = 0x200, moreData = 0x800007D2;
        if (PdhGetFormattedCounterArray(_gpuCounter, asDouble, ref size, out _, IntPtr.Zero) != moreData) return result;
        IntPtr buffer = Marshal.AllocHGlobal(size);
        try
        {
            if (PdhGetFormattedCounterArray(_gpuCounter, asDouble, ref size, out int count, buffer) != 0) return result;
            var engines = new Dictionary<(uint Pid, string Engine), double>();
            for (int i = 0; i < count; i++)
            {
                IntPtr item = buffer + i * 24;   // name, status, value
                if (Marshal.ReadInt32(item, 8) is not (0 or 1)) continue;
                double value = BitConverter.Int64BitsToDouble(Marshal.ReadInt64(item, 16));
                if (value <= 0) continue;
                // pid_1234_luid_0x00000000_0x0000A1B2_phys_0_eng_3_engtype_3D
                string[] parts = (Marshal.PtrToStringUni(Marshal.ReadIntPtr(item)) ?? "").Split('_', 3);
                if (parts.Length < 3 || !uint.TryParse(parts[1], out uint pid)) continue;
                engines[(pid, parts[2])] = engines.GetValueOrDefault((pid, parts[2])) + value;
            }
            GpuTotal = Math.Min(100, engines.GroupBy(e => e.Key.Engine).Select(g => g.Sum(e => e.Value)).DefaultIfEmpty(0).Max());
            foreach (var ((pid, _), value) in engines) result[pid] = Math.Max(result.GetValueOrDefault(pid), value);
            return result;
        }
        finally { Marshal.FreeHGlobal(buffer); }
    }

    public void Dispose()
    {
        if (_query != IntPtr.Zero) PdhCloseQuery(_query);
        _query = _gpuCounter = IntPtr.Zero;
    }

    [DllImport("ntdll.dll")]
    private static extern int NtQuerySystemInformation(int kind, IntPtr buffer, int size, out int needed);
    [DllImport("pdh.dll", EntryPoint = "PdhOpenQueryW", CharSet = CharSet.Unicode)]
    private static extern uint PdhOpenQuery(string? source, IntPtr user, out IntPtr query);
    [DllImport("pdh.dll", EntryPoint = "PdhAddEnglishCounterW", CharSet = CharSet.Unicode)]
    private static extern uint PdhAddEnglishCounter(IntPtr query, string path, IntPtr user, out IntPtr counter);
    [DllImport("pdh.dll")]
    private static extern uint PdhCollectQueryData(IntPtr query);
    [DllImport("pdh.dll", EntryPoint = "PdhGetFormattedCounterArrayW", CharSet = CharSet.Unicode)]
    private static extern uint PdhGetFormattedCounterArray(IntPtr counter, uint format, ref int size, out int count, IntPtr buffer);
    [DllImport("pdh.dll")]
    private static extern uint PdhCloseQuery(IntPtr query);
}

/// <summary>One line of the Programs page. The lines stay in place and only change what they show.</summary>
public sealed class ProgramRow : Observable
{
    private ImageSource? _icon;
    public ImageSource? Icon { get => _icon; set => Set(ref _icon, value); }

    private string _name = "", _count = "", _cpu = "", _gpu = "", _memory = "";
    public string Name { get => _name; set => Set(ref _name, value); }
    /// <summary>"23 processos", or nothing when it is just one.</summary>
    public string Count { get => _count; set => Set(ref _count, value); }
    public string Cpu { get => _cpu; set => Set(ref _cpu, value); }
    public string Gpu { get => _gpu; set => Set(ref _gpu, value); }
    public string Memory { get => _memory; set => Set(ref _memory, value); }

    // How strong the colour behind each number is, 0 to 1.
    private double _cpuHeat, _gpuHeat, _memoryHeat;
    public double CpuHeat { get => _cpuHeat; set => Set(ref _cpuHeat, value); }
    public double GpuHeat { get => _gpuHeat; set => Set(ref _gpuHeat, value); }
    public double MemoryHeat { get => _memoryHeat; set => Set(ref _memoryHeat, value); }
}

/// <summary>The "Programas" page: who is using the processor, the graphics card and the memory, next to their temperatures.</summary>
public sealed class ProgramsPage() : Page("Programas", "programs")
{
    private const int Lines = 15;
    private ProgramMeter? _meter;
    private Dictionary<string, ProgramUse> _smooth = [];
    private bool _isReading, _stopAfter;
    private double _gpuTotal;

    public ObservableCollection<ProgramRow> Rows { get; } = [];

    /// <summary>"cpu", "gpu" or "ram": the column the list is sorted by.</summary>
    private string _sort = "cpu";
    public string Sort
    {
        get => _sort;
        set
        {
            if (!Set(ref _sort, value)) return;
            Notify(nameof(ByCpu)); Notify(nameof(ByGpu)); Notify(nameof(ByMemory));
            Fill();
        }
    }
    public bool ByCpu => Sort == "cpu";
    public bool ByGpu => Sort == "gpu";
    public bool ByMemory => Sort == "ram";

    private string _cpuNow = "—", _gpuNow = "—", _memoryNow = "—";
    /// <summary>"72 °C · 34 %", under the name of the column.</summary>
    public string CpuNow { get => _cpuNow; private set => Set(ref _cpuNow, value); }
    public string GpuNow { get => _gpuNow; private set => Set(ref _gpuNow, value); }
    public string MemoryNow { get => _memoryNow; private set => Set(ref _memoryNow, value); }

    private bool _isMeasuring = true;
    public bool IsMeasuring { get => _isMeasuring; private set => Set(ref _isMeasuring, value); }

    /// <summary>The temperatures and usages above the columns, on every reading.</summary>
    public void Show(IReadOnlyDictionary<string, double> values)
    {
        string Now(string temp, string load) => string.Join(" · ", new[]
        {
            values.TryGetValue(temp, out double t) ? L.Temp(t) : "",
            values.TryGetValue(load, out double u) ? Percent(u) : "",
        }.Where(s => s.Length > 0).DefaultIfEmpty("—"));
        CpuNow = Now("cpu-temp", "cpu-load");
        // The sensors don't give the usage of every card (Intel's, for one); Windows does.
        GpuNow = values.ContainsKey("gpu-load") || IsMeasuring ? Now("gpu-temp", "gpu-load")
            : Now("gpu-temp", "") is var temp && temp != "—" ? $"{temp} · {Percent(_gpuTotal)}" : Percent(_gpuTotal);
        MemoryNow = Now("", "ram-load");
    }

    /// <summary>A new reading of every program, off the screen's thread.</summary>
    public async Task RefreshAsync()
    {
        if (_isReading) return;
        _isReading = true;
        IReadOnlyList<ProgramUse>? read;
        try { read = await Task.Run(() => (_meter ??= new ProgramMeter()).Read()); }
        finally { _isReading = false; }
        if (_stopAfter) { Stop(); return; }
        if (read is null) return;
        _gpuTotal = IsMeasuring ? _meter!.GpuTotal : _gpuTotal * 0.6 + _meter!.GpuTotal * 0.4;
        // Averaged with the readings before, so the list doesn't jump around every second.
        _smooth = read.ToDictionary(p => p.File, p => _smooth.TryGetValue(p.File, out ProgramUse? old)
            ? p with { Cpu = old.Cpu * 0.6 + p.Cpu * 0.4, Gpu = old.Gpu * 0.6 + p.Gpu * 0.4 } : p, StringComparer.OrdinalIgnoreCase);
        Fill();
        IsMeasuring = false;
    }

    /// <summary>When the page leaves the screen: nothing is measured until it comes back.</summary>
    public void Stop()
    {
        _stopAfter = _isReading;   // not while it is being used on the other thread
        if (_isReading) return;
        if (_meter is null) return;
        _meter.Dispose();
        _meter = null;
        _smooth = [];
        Rows.Clear();
        IsMeasuring = true;
    }

    private void Fill()
    {
        double Key(ProgramUse p) => Sort switch { "gpu" => p.Gpu, "ram" => p.Memory, _ => p.Cpu };
        var top = _smooth.Values.OrderByDescending(p => Math.Round(Key(p), 1)).ThenByDescending(p => p.Memory).Take(Lines).ToList();
        double total = GC.GetGCMemoryInfo().TotalAvailableMemoryBytes;
        while (Rows.Count > top.Count) Rows.RemoveAt(Rows.Count - 1);
        while (Rows.Count < top.Count) Rows.Add(new ProgramRow());
        for (int i = 0; i < top.Count; i++)
        {
            ProgramUse p = top[i];
            ProgramRow row = Rows[i];
            (row.Name, row.Icon) = ProgramNames.For(p);
            row.Count = p.Processes > 1 ? (L.English ? $"{p.Processes} processes" : $"{p.Processes} processos") : "";
            row.Cpu = Percent(p.Cpu, 1);
            row.Gpu = Percent(p.Gpu, 1);
            row.Memory = p.Memory >= 1L << 30 ? $"{(p.Memory / (double)(1L << 30)).ToString("0.0", L.Culture)} GB" : $"{(p.Memory / (double)(1L << 20)).ToString("0", L.Culture)} MB";
            // Full colour at half the processor or card, and at a quarter of the memory.
            row.CpuHeat = Heat(p.Cpu / 50);
            row.GpuHeat = Heat(p.Gpu / 50);
            row.MemoryHeat = Heat(p.Memory / total * 4);
        }
    }

    private static double Heat(double share) => share < 0.02 ? 0 : 0.08 + 0.42 * Math.Min(1, share);
    private static string Percent(double v, int decimals = 0) => v.ToString(decimals == 0 ? "0" : "0.0", L.Culture) + " %";
}

/// <summary>The name people know a program by, and its icon; read from its file once and remembered.</summary>
public static class ProgramNames
{
    private static readonly Dictionary<string, (string Name, ImageSource? Icon)> Known = new(StringComparer.OrdinalIgnoreCase);

    // Parts of Windows whose own name says little.
    private static readonly Dictionary<string, string> Windows = new(StringComparer.OrdinalIgnoreCase)
    {
        ["System"] = "Núcleo do Windows", ["svchost.exe"] = "Serviços do Windows", ["dwm.exe"] = "Desenho das janelas do Windows",
        ["Memory Compression"] = "Memória comprimida do Windows", ["Registry"] = "Registro do Windows", ["csrss.exe"] = "Núcleo do Windows (csrss)",
        ["MsMpEng.exe"] = "Antivírus do Windows (Defender)", ["SearchIndexer.exe"] = "Busca do Windows", ["audiodg.exe"] = "Áudio do Windows",
    };

    public static (string Name, ImageSource? Icon) For(ProgramUse program)
    {
        if (Known.TryGetValue(program.File, out var known)) return known;
        string? path = GameFinder.PathOf(program.Pid);
        string name = Windows.TryGetValue(program.File, out string? own) ? L.T(own) : Described(path) ?? Path.GetFileNameWithoutExtension(program.File);
        return Known[program.File] = (name, IconOf(path));
    }

    private static string? Described(string? path)
    {
        if (path is null) return null;
        try
        {
            string? text = FileVersionInfo.GetVersionInfo(path).FileDescription?.Trim();
            return string.IsNullOrEmpty(text) ? null : text;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return null; }
    }

    private static ImageSource? IconOf(string? path)
    {
        if (path is null) return null;
        var icons = new IntPtr[1];
        if (ExtractIconEx(path, 0, icons, null, 1) == 0 || icons[0] == IntPtr.Zero) return null;
        try
        {
            var image = Imaging.CreateBitmapSourceFromHIcon(icons[0], Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
            image.Freeze();
            return image;
        }
        catch (Exception e) when (e is COMException or ArgumentException) { return null; }
        finally { DestroyIcon(icons[0]); }
    }

    [DllImport("shell32.dll", EntryPoint = "ExtractIconExW", CharSet = CharSet.Unicode)]
    private static extern uint ExtractIconEx(string file, int index, IntPtr[] large, IntPtr[]? small, uint count);
    [DllImport("user32.dll")]
    private static extern bool DestroyIcon(IntPtr icon);
}
