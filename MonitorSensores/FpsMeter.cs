using System.Runtime.InteropServices;

namespace MonitorSensores;

/// <summary>
/// Frames per second of the program in front. Windows itself reports every frame a program presents (ETW events,
/// the same source as PresentMon), so nothing is injected into the game. Needs administrator rights; without them
/// there is simply no reading.
/// </summary>
public sealed class FpsMeter : IDisposable
{
    private const string SessionName = "Sensora-FPS";
    private const long Second = 10_000_000;   // event times are in 100 ns units

    // Where a frame was reported, most precise first. Vulkan and OpenGL games only show up in the graphics kernel.
    private const int Dxgi = 0, D3D9 = 1, Kernel = 2;
    private static readonly (Guid Id, ulong Keyword, ushort PresentEvent)[] Providers =
    [
        (new("CA11C036-0102-4A2D-A6AD-F03CFED5D3C9"), 0x2, 42),
        (new("783ACA0A-790E-4D7F-8451-AA850511C6B9"), 0x2, 1),
        (new("802EC45A-1E99-4B83-9920-87C98277BA9D"), 0x8000000, 184),
    ];

    // Frame times of the last second, by program and swap chain (a program can draw more than one).
    private readonly Dictionary<(uint Pid, int Source, long Chain), Queue<long>> _frames = [];
    private readonly Dictionary<uint, FrameStats> _followed = [];
    private readonly EventCallback _callback;   // a field, so it outlives the native calls
    private readonly ulong _trace = InvalidTrace;
    private bool _stopped;

    public FpsMeter()
    {
        _callback = OnEvent;
        StopSession();   // one left behind if the app was killed
        if (!StartSession(out ulong session)) return;
        AppDomain.CurrentDomain.ProcessExit += OnProcessExit;

        foreach (var (id, keyword, presentEvent) in Providers) Enable(session, id, keyword, presentEvent);

        var log = new EVENT_TRACE_LOGFILE
        {
            LoggerName = Marshal.StringToHGlobalUni(SessionName),
            ProcessTraceMode = 0x100 | 0x10000000,   // real time, EVENT_RECORD callback
            EventRecordCallback = Marshal.GetFunctionPointerForDelegate(_callback),
        };
        _trace = OpenTrace(ref log);
        Marshal.FreeHGlobal(log.LoggerName);
        if (_trace == InvalidTrace)
        {
            Dispose();
            return;
        }
        new Thread(() =>
        {
            ProcessTrace([_trace], 1, IntPtr.Zero, IntPtr.Zero);   // returns when the session stops
            GC.KeepAlive(this);
        }) { IsBackground = true, Name = "Sensora FPS" }.Start();
    }

    /// <summary>FPS of the program in front, or null when it isn't drawing continuously (desktop, most ordinary windows).</summary>
    public double? Read()
    {
        IntPtr window = GetForegroundWindow();
        GetWindowThreadProcessId(window, out uint pid);
        GetWindowThreadProcessId(GetShellWindow(), out uint shell);
        long now = DateTime.UtcNow.ToFileTimeUtc();

        lock (_frames)
        {
            // Events arrive up to a second late, so only a longer silence means it stopped drawing.
            foreach (var key in _frames.Where(f => now - f.Value.Last() > 3 * Second).Select(f => f.Key).ToList())
                _frames.Remove(key);
            if (pid == 0 || pid == shell || pid == Environment.ProcessId) return null;

            return _frames.Where(f => f.Key.Pid == pid)
                .GroupBy(f => f.Key.Source)
                .MinBy(g => g.Key)?
                .Max(f => Rate(f.Value));
        }
    }

    /// <summary>From now on, also counts every frame of this program (for the game summary).</summary>
    public void Follow(uint pid, FrameStats stats) { lock (_frames) _followed[pid] = stats; }
    public void Unfollow(uint pid) { lock (_frames) _followed.Remove(pid); }

    private static double? Rate(Queue<long> times)
    {
        double span = (times.Last() - times.Peek()) / (double)Second;
        // A few frames in a burst are a window repainting, not a game.
        return times.Count >= 5 && span >= 0.5 ? (times.Count - 1) / span : null;
    }

    private void OnEvent(ref EVENT_RECORD e)
    {
        int source = -1;
        for (int i = 0; i < Providers.Length; i++)
            if (e.Id == Providers[i].PresentEvent && e.ProviderId == Providers[i].Id) source = i;
        if (source < 0) return;

        long chain = 0;
        if (source != Kernel)
        {
            // Data: the swap chain's address (4 bytes in a 32-bit game), then the flags.
            int pointer = (e.Flags & 0x20) != 0 ? 4 : 8;
            if (e.UserDataLength < pointer + 4) return;
            chain = pointer == 4 ? Marshal.ReadInt32(e.UserData) : Marshal.ReadInt64(e.UserData);
            if (source == Dxgi && (Marshal.ReadInt32(e.UserData, pointer) & 1) != 0) return;   // DXGI_PRESENT_TEST: draws nothing
        }

        lock (_frames)
        {
            var key = (e.ProcessId, source, chain);
            if (!_frames.TryGetValue(key, out Queue<long>? times)) _frames[key] = times = new();
            times.Enqueue(e.TimeStamp);
            while (e.TimeStamp - times.Peek() > Second) times.Dequeue();
            if (_followed.Count > 0 && _followed.TryGetValue(e.ProcessId, out FrameStats? stats)) stats.Add(source, chain, e.TimeStamp);
        }
    }

    public void Dispose()
    {
        if (_stopped) return;
        _stopped = true;
        AppDomain.CurrentDomain.ProcessExit -= OnProcessExit;
        StopSession();
        if (_trace != InvalidTrace) CloseTrace(_trace);
    }

    private void OnProcessExit(object? sender, EventArgs e) => Dispose();

    // ---------- Windows event tracing ----------

    private static bool StartSession(out ulong session)
    {
        IntPtr p = NewProperties();
        try { return StartTrace(out session, SessionName, p) == 0; }
        finally { Marshal.FreeHGlobal(p); }
    }

    private static void StopSession()
    {
        IntPtr p = NewProperties();
        try { ControlTrace(0, SessionName, p, 1); }
        finally { Marshal.FreeHGlobal(p); }
    }

    private static IntPtr NewProperties()
    {
        int header = Marshal.SizeOf<EVENT_TRACE_PROPERTIES>();
        int size = header + 2 * 256;   // Windows writes the session name after the struct
        IntPtr p = Marshal.AllocHGlobal(size);
        Marshal.Copy(new byte[size], 0, p, size);
        Marshal.StructureToPtr(new EVENT_TRACE_PROPERTIES
        {
            WnodeSize = (uint)size,
            ClientContext = 1,            // high-resolution clock
            WnodeFlags = 0x20000,         // WNODE_FLAG_TRACED_GUID
            BufferSize = 64,              // KB
            LogFileMode = 0x100 | 0x10000000,   // real time; buffers shared by all cores, to use less memory
            FlushTimer = 1,
            LoggerNameOffset = (uint)header,
        }, p, false);
        return p;
    }

    /// <summary>Asks a provider only for its "frame presented" event.</summary>
    private static void Enable(ulong session, Guid provider, ulong keyword, ushort eventId)
    {
        IntPtr ids = Marshal.AllocHGlobal(6), filter = Marshal.AllocHGlobal(16);
        try
        {
            Marshal.WriteInt16(ids, 0, 1);      // FilterIn = true
            Marshal.WriteInt16(ids, 2, 1);      // one event
            Marshal.WriteInt16(ids, 4, (short)eventId);
            Marshal.WriteInt64(filter, 0, ids);
            Marshal.WriteInt32(filter, 8, 6);
            Marshal.WriteInt32(filter, 12, unchecked((int)0x80000200));   // EVENT_FILTER_TYPE_EVENT_ID
            var parameters = new ENABLE_TRACE_PARAMETERS { Version = 2, EnableFilterDesc = filter, FilterDescCount = 1 };
            EnableTraceEx2(session, provider, 1, 4, keyword, 0, 0, parameters);
        }
        finally
        {
            Marshal.FreeHGlobal(filter);
            Marshal.FreeHGlobal(ids);
        }
    }

    private const ulong InvalidTrace = ulong.MaxValue;

    private delegate void EventCallback(ref EVENT_RECORD e);

    [StructLayout(LayoutKind.Sequential)]
    private struct EVENT_TRACE_PROPERTIES
    {
        public uint WnodeSize, ProviderId;
        public ulong HistoricalContext;
        public long TimeStamp;
        public Guid Guid;
        public uint ClientContext, WnodeFlags;
        public uint BufferSize, MinimumBuffers, MaximumBuffers, MaximumFileSize, LogFileMode, FlushTimer, EnableFlags;
        public int AgeLimit;
        public uint NumberOfBuffers, FreeBuffers, EventsLost, BuffersWritten, LogBuffersLost, RealTimeBuffersLost;
        public IntPtr LoggerThreadId;
        public uint LogFileNameOffset, LoggerNameOffset;
    }

    /// <summary>Only the fields used here, at their 64-bit offsets.</summary>
    [StructLayout(LayoutKind.Explicit, Size = 448)]
    private struct EVENT_TRACE_LOGFILE
    {
        [FieldOffset(8)] public IntPtr LoggerName;
        [FieldOffset(28)] public uint ProcessTraceMode;
        [FieldOffset(424)] public IntPtr EventRecordCallback;
    }

    /// <summary>Only the fields used here, at their 64-bit offsets.</summary>
    [StructLayout(LayoutKind.Explicit, Size = 112)]
    private struct EVENT_RECORD
    {
        [FieldOffset(4)] public ushort Flags;
        [FieldOffset(12)] public uint ProcessId;
        [FieldOffset(16)] public long TimeStamp;
        [FieldOffset(24)] public Guid ProviderId;
        [FieldOffset(40)] public ushort Id;
        [FieldOffset(86)] public ushort UserDataLength;
        [FieldOffset(96)] public IntPtr UserData;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct ENABLE_TRACE_PARAMETERS
    {
        public uint Version, EnableProperty, ControlFlags;
        public Guid SourceId;
        public IntPtr EnableFilterDesc;
        public uint FilterDescCount;
    }

    [DllImport("advapi32.dll", EntryPoint = "StartTraceW", CharSet = CharSet.Unicode)]
    private static extern int StartTrace(out ulong session, string name, IntPtr properties);

    [DllImport("advapi32.dll", EntryPoint = "ControlTraceW", CharSet = CharSet.Unicode)]
    private static extern int ControlTrace(ulong session, string name, IntPtr properties, uint control);

    [DllImport("advapi32.dll")]
    private static extern int EnableTraceEx2(ulong session, in Guid provider, uint control, byte level,
        ulong matchAny, ulong matchAll, uint timeout, in ENABLE_TRACE_PARAMETERS parameters);

    [DllImport("advapi32.dll", EntryPoint = "OpenTraceW")]
    private static extern ulong OpenTrace(ref EVENT_TRACE_LOGFILE log);

    [DllImport("advapi32.dll")]
    private static extern int ProcessTrace(ulong[] traces, uint count, IntPtr start, IntPtr end);

    [DllImport("advapi32.dll")]
    private static extern int CloseTrace(ulong trace);

    [DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll")]
    private static extern IntPtr GetShellWindow();

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(IntPtr hwnd, out uint pid);
}

/// <summary>
/// How long each frame of a game took, from start to end, without keeping one number per frame: it only counts
/// how many fell in each slice of time, so an evening of playing takes as little memory as a minute.
/// </summary>
public sealed class FrameStats
{
    // Slices of 0.05 ms up to 50 ms (20 FPS), then of 0.5 ms up to one second.
    private const int Fine = 1000, Coarse = 1900;
    private const double FineMs = 0.05, CoarseMs = 0.5, FineEnd = Fine * FineMs;

    private sealed class Chain
    {
        public long First, Last;
        public double TotalMs;
        public long Count;
        public readonly int[] Slices = new int[Fine + Coarse];
    }

    private readonly Dictionary<(int Source, long Chain), Chain> _chains = [];

    /// <summary>Off while the game is minimised or behind another window: games slow themselves down there.</summary>
    public volatile bool Counting = true;

    /// <summary>One more frame. Only called by the FpsMeter, one at a time.</summary>
    internal void Add(int source, long chain, long time)
    {
        lock (_chains)
        {
            if (!_chains.TryGetValue((source, chain), out Chain? c))
            {
                _chains[(source, chain)] = new Chain { First = time, Last = time };
                return;
            }
            double ms = (time - c.Last) / 10_000.0;
            c.Last = time;
            // A second or more without a frame is a loading screen, not a slow frame.
            if (!Counting || ms is <= 0 or >= 1000) return;
            c.Slices[ms < FineEnd ? (int)(ms / FineMs) : Fine + (int)((ms - FineEnd) / CoarseMs)]++;
            c.TotalMs += ms;
            c.Count++;
        }
    }

    /// <summary>Average FPS and the FPS of the slowest 1% of the frames, or null when too few were seen.</summary>
    public (double Average, double Low)? Result()
    {
        lock (_chains)
        {
            // The same frame can be reported by more than one source: take the most precise one that saw the game,
            // not one that only saw its opening screen.
            var sources = _chains.GroupBy(c => c.Key.Source).Select(g => (Source: g.Key, Chains: MainOnes(g.Select(c => c.Value)))).ToList();
            if (sources.Count == 0) return null;
            double longest = sources.Max(s => s.Chains.Sum(c => c.TotalMs));
            var chains = sources.Where(s => s.Chains.Sum(c => c.TotalMs) >= longest / 2).MinBy(s => s.Source).Chains;

            long count = chains.Sum(c => c.Count);
            if (count < 100) return null;
            long slow = 0;
            for (int i = Fine + Coarse - 1; i >= 0; i--)
            {
                slow += chains.Sum(c => (long)c.Slices[i]);
                if (slow * 100 < count) continue;
                double ms = i < Fine ? (i + 0.5) * FineMs : FineEnd + (i - Fine + 0.5) * CoarseMs;
                double average = count * 1000 / chains.Sum(c => c.TotalMs);
                return (average, Math.Min(average, 1000 / ms));
            }
            return null;
        }
    }

    /// <summary>
    /// A game that changes resolution goes on in a new swap chain, so chains that follow one another are added up;
    /// one drawn at the same time as the main one (a small extra window) is left out.
    /// </summary>
    private static List<Chain> MainOnes(IEnumerable<Chain> all)
    {
        var chosen = new List<Chain>();
        foreach (Chain c in all.OrderByDescending(c => c.Count))
            if (chosen.All(o => c.Last <= o.First || c.First >= o.Last)) chosen.Add(c);
        return chosen;
    }
}
