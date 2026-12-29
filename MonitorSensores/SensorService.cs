using System.Runtime.InteropServices;
using LibreHardwareMonitor.Hardware;
using Microsoft.Win32.SafeHandles;

namespace MonitorSensores;

public sealed record SensorReading(string Key, string Name, SensorType Type, float? Value);

public sealed record HardwareReading(string Key, string Name, HardwareType Type, IReadOnlyList<SensorReading> Sensors);

/// <summary>
/// Owns the LibreHardwareMonitor session and turns each refresh into plain records,
/// so the UI never touches library objects from another thread.
/// </summary>
public sealed class SensorService : IDisposable
{
    private readonly Computer _computer;
    private readonly object _gate = new();

    public SensorService()
    {
        _computer = new Computer
        {
            IsCpuEnabled = true,
            IsGpuEnabled = true,
            IsMotherboardEnabled = true,
            IsMemoryEnabled = true,
            IsStorageEnabled = true,
            IsBatteryEnabled = true,
        };
        _computer.Open();
    }

    public IReadOnlyList<HardwareReading> Read()
    {
        lock (_gate)
        {
            var result = new List<HardwareReading>();
            foreach (IHardware hardware in _computer.Hardware)
                Collect(hardware, result);
            return result;
        }
    }

    /// <summary>The laptop's battery (some have two), or nothing on a desktop.</summary>
    public IReadOnlyList<HardwareReading> Batteries()
    {
        lock (_gate)
        {
            var result = new List<HardwareReading>();
            foreach (IHardware hardware in _computer.Hardware.Where(h => h.HardwareType == HardwareType.Battery))
                Collect(hardware, result);
            return result;
        }
    }

    private static void Collect(IHardware hardware, List<HardwareReading> result)
    {
        hardware.Update();
        var sensors = hardware.Sensors
            .Select(s => new SensorReading(s.Identifier.ToString(), s.Name, s.SensorType, s.Value))
            .ToList();
        result.Add(new HardwareReading(hardware.Identifier.ToString(), hardware.Name, hardware.HardwareType, sensors));

        foreach (IHardware sub in hardware.SubHardware)
            Collect(sub, result);
    }

    /// <summary>
    /// Whether the PawnIO driver is running: opens its device with the same call the sensor library makes,
    /// so it needs administrator rights too. Its registry key is no proof, because uninstalling PawnIO leaves the key behind.
    /// </summary>
    public static bool IsPawnIoInstalled()
    {
        const uint readWrite = 3, shareReadWrite = 3, openExisting = 3, normalAttributes = 0x80;
        using SafeFileHandle device = CreateFile(@"\\?\GLOBALROOT\Device\PawnIO", readWrite, shareReadWrite, IntPtr.Zero, openExisting, normalAttributes, IntPtr.Zero);
        return !device.IsInvalid;
    }

    [DllImport("kernel32.dll", EntryPoint = "CreateFileW", CharSet = CharSet.Unicode)]
    private static extern SafeFileHandle CreateFile(string name, uint access, uint share, IntPtr security, uint disposition, uint flags, IntPtr template);

    /// <summary>
    /// Runs the official PawnIO installer with no window. The app already runs as administrator,
    /// so there is no extra Windows prompt. Gives up after two minutes.
    /// </summary>
    public static async Task InstallPawnIoAsync(string setupPath)
    {
        using var setup = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(setupPath, "-install -silent")
        {
            UseShellExecute = false,
            CreateNoWindow = true,
        })!;
        using var timeout = new CancellationTokenSource(TimeSpan.FromMinutes(2));
        try { await setup.WaitForExitAsync(timeout.Token); }
        catch (OperationCanceledException) { }
    }

    public void Dispose()
    {
        lock (_gate)
            _computer.Close();
    }
}
