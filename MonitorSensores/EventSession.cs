using System.Runtime.InteropServices;

namespace MonitorSensores;

/// <summary>
/// Listens to events Windows itself reports (ETW), live and only the ones asked for. Nothing is written to disk.
/// Needs administrator rights; without them IsRunning is false and no event arrives.
/// </summary>
public sealed class EventSession : IDisposable
{
    public delegate void EventCallback(ref EventRecord e);

    private readonly string _name;
    private readonly EventCallback _callback;   // a field, so it outlives the native calls
    private readonly ulong _trace = InvalidTrace;
    private bool _stopped;

    public bool IsRunning => _trace != InvalidTrace && !_stopped;

    public EventSession(string name, IEnumerable<(Guid Id, ulong Keyword, ushort[] Events)> providers, EventCallback callback)
    {
        _name = name;
        _callback = callback;
        StopSession();   // one left behind if the app was killed
        if (!StartSession(out ulong session)) return;
        AppDomain.CurrentDomain.ProcessExit += OnProcessExit;

        foreach (var (id, keyword, events) in providers) Enable(session, id, keyword, events);

        var log = new EVENT_TRACE_LOGFILE
        {
            LoggerName = Marshal.StringToHGlobalUni(_name),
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
        }) { IsBackground = true, Name = _name }.Start();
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

    private bool StartSession(out ulong session)
    {
        IntPtr p = NewProperties();
        try { return StartTrace(out session, _name, p) == 0; }
        finally { Marshal.FreeHGlobal(p); }
    }

    private void StopSession()
    {
        IntPtr p = NewProperties();
        try { ControlTrace(0, _name, p, 1); }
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

    /// <summary>Asks a provider only for the events in the list.</summary>
    private static void Enable(ulong session, Guid provider, ulong keyword, ushort[] eventIds)
    {
        int size = 4 + 2 * eventIds.Length;
        IntPtr ids = Marshal.AllocHGlobal(size), filter = Marshal.AllocHGlobal(16);
        try
        {
            Marshal.WriteInt16(ids, 0, 1);      // FilterIn = true
            Marshal.WriteInt16(ids, 2, (short)eventIds.Length);
            for (int i = 0; i < eventIds.Length; i++) Marshal.WriteInt16(ids, 4 + 2 * i, (short)eventIds[i]);
            Marshal.WriteInt64(filter, 0, ids);
            Marshal.WriteInt32(filter, 8, size);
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
    public struct EventRecord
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
}
