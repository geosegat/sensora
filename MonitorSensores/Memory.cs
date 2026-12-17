using System.Runtime;
using System.Runtime.InteropServices;

namespace MonitorSensores;

/// <summary>
/// Gives memory back to Windows while the Sensora sits in the tray: compacts what .NET holds and lets
/// Windows take back the pages that are not in use. Whatever is still needed comes back on its own.
/// </summary>
public static class Memory
{
    public static void Trim()
    {
        GCSettings.LargeObjectHeapCompactionMode = GCLargeObjectHeapCompactionMode.CompactOnce;
        GC.Collect(2, GCCollectionMode.Forced, blocking: true, compacting: true);
        GC.WaitForPendingFinalizers();
        SetProcessWorkingSetSize(GetCurrentProcess(), -1, -1);
    }

    [DllImport("kernel32.dll")]
    private static extern IntPtr GetCurrentProcess();

    [DllImport("kernel32.dll")]
    private static extern bool SetProcessWorkingSetSize(IntPtr process, nint min, nint max);
}
