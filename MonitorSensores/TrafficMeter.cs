using System.Diagnostics;
using System.Runtime.InteropServices;

namespace MonitorSensores;

/// <summary>
/// How fast each app is downloading and uploading right now. Windows reports the size of every transfer (ETW
/// events, the same source as Resource Monitor), so no driver is installed and the traffic is not touched.
/// The events never carry content. From each one this takes the program and the size; the address is only
/// compared with this PC's own, to leave out programs talking to each other inside it, and is not kept.
/// </summary>
public sealed class TrafficMeter : IDisposable
{
    private static readonly Guid KernelNetwork = new("7DD42A49-5329-4832-8DFD-43D979153A88");
    private static readonly TimeSpan RateWindow = TimeSpan.FromSeconds(4);
    /// <summary>A quiet app stays in the list this long, so lines don't blink in and out.</summary>
    private static readonly TimeSpan KeepWindow = TimeSpan.FromSeconds(15);

    private readonly Dictionary<uint, (long Down, long Up)> _pending = [];
    private readonly Dictionary<uint, string> _ids = [];
    private readonly Queue<(TimeSpan From, TimeSpan To, Dictionary<string, (long Down, long Up)> Bytes)> _samples = [];
    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private readonly EventSession _session;
    private TimeSpan _lastRead;

    public TrafficMeter() => _session = new EventSession("Sensora-Network",
        [(KernelNetwork, 0x30, [10, 11, 26, 27, 42, 43, 58, 59])], OnEvent);   // sent and received, TCP and UDP, IPv4 and IPv6

    /// <summary>False without administrator rights.</summary>
    public bool IsRunning => _session.IsRunning;

    /// <summary>Bytes per second by app id, averaged over the last few seconds.</summary>
    public Dictionary<string, (double Down, double Up)> Read()
    {
        KeyValuePair<uint, (long Down, long Up)>[] pending;
        lock (_pending)
        {
            pending = [.. _pending];
            _pending.Clear();
        }

        var bytes = new Dictionary<string, (long Down, long Up)>(StringComparer.OrdinalIgnoreCase);
        foreach (var (pid, moved) in pending)
        {
            // Asked every time, because Windows reuses the numbers of closed programs.
            if (AppIdentity.IdOf(pid) is { } id) _ids[pid] = id;
            string app = _ids.GetValueOrDefault(pid, "");
            var sum = bytes.GetValueOrDefault(app);
            bytes[app] = (sum.Down + moved.Down, sum.Up + moved.Up);
        }

        TimeSpan now = _clock.Elapsed;
        _samples.Enqueue((_lastRead, now, bytes));
        _lastRead = now;
        while (now - _samples.Peek().To > KeepWindow) _samples.Dequeue();

        var result = new Dictionary<string, (double Down, double Up)>(StringComparer.OrdinalIgnoreCase);
        var recent = _samples.Where(s => now - s.To < RateWindow).ToList();
        double seconds = Math.Max(0.5, (now - recent[0].From).TotalSeconds);
        foreach (string app in _samples.SelectMany(s => s.Bytes.Keys).Distinct(StringComparer.OrdinalIgnoreCase))
            result[app] = (recent.Sum(s => s.Bytes.GetValueOrDefault(app).Down) / seconds,
                           recent.Sum(s => s.Bytes.GetValueOrDefault(app).Up) / seconds);
        return result;
    }

    private void OnEvent(ref EventSession.EventRecord e)
    {
        if (e.ProviderId != KernelNetwork) return;
        bool? received = e.Id switch { 11 or 27 or 43 or 59 => true, 10 or 26 or 42 or 58 => false, _ => null };
        if (received is null) return;

        // Data: program (4 bytes), size (4), then the two addresses (4 bytes each in IPv4, 16 in IPv6).
        int address = e.Id is 26 or 27 or 58 or 59 ? 16 : 4;
        if (e.UserDataLength < 8 + 2 * address || StaysInThisPc(e.UserData + 8, address)) return;
        uint pid = (uint)Marshal.ReadInt32(e.UserData);
        uint size = (uint)Marshal.ReadInt32(e.UserData, 4);

        lock (_pending)
        {
            var sum = _pending.GetValueOrDefault(pid);
            _pending[pid] = received.Value ? (sum.Down + size, sum.Up) : (sum.Down, sum.Up + size);
        }
    }

    /// <summary>Both ends are the same address, or one is the loopback (127.x.x.x or ::1).</summary>
    private static unsafe bool StaysInThisPc(IntPtr addresses, int length)
    {
        var both = new ReadOnlySpan<byte>((void*)addresses, 2 * length);
        ReadOnlySpan<byte> a = both[..length], b = both[length..];
        return a.SequenceEqual(b) || IsLoopback(a) || IsLoopback(b);
    }

    private static bool IsLoopback(ReadOnlySpan<byte> ip) =>
        ip.Length == 4 ? ip[0] == 127 : ip[15] == 1 && ip[..15].IndexOfAnyExcept((byte)0) < 0;

    public void Dispose() => _session.Dispose();
}
