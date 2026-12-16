using System.Runtime.InteropServices;

namespace MonitorSensores;

/// <summary>
/// Reads Plug and Play device properties straight from Windows (cfgmgr32), such as the product name the
/// device itself reports over USB ("Gaming KB", "G502 HERO"), which WMI only shows as "USB Input Device".
/// </summary>
internal static class DeviceProperties
{
    [StructLayout(LayoutKind.Sequential)]
    private struct DEVPROPKEY
    {
        public Guid fmtid;
        public uint pid;
    }

    private const uint DEVPROP_TYPE_STRING = 0x12;

    [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode)]
    private static extern int CM_Locate_DevNodeW(out uint devInst, string deviceId, uint flags);

    [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode)]
    private static extern int CM_Get_DevNode_PropertyW(uint devInst, ref DEVPROPKEY key, out uint type, byte[]? buffer, ref uint size, uint flags);

    [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode)]
    private static extern int CM_Get_Parent(out uint parent, uint devInst, uint flags);

    [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode)]
    private static extern int CM_Get_Device_IDW(uint devInst, char[] buffer, int length, uint flags);

    // DEVPKEY_Device_BusReportedDeviceDesc
    private static DEVPROPKEY BusName = new() { fmtid = new Guid("540b947e-8b40-45bc-a8a2-6a0b894cbda2"), pid = 4 };

    /// <summary>The product name the device reports about itself, or null.</summary>
    public static string? ReportedName(string instanceId)
    {
        if (CM_Locate_DevNodeW(out uint node, instanceId, 0) != 0) return null;
        uint size = 0;
        CM_Get_DevNode_PropertyW(node, ref BusName, out _, null, ref size, 0);
        if (size == 0) return null;
        var buffer = new byte[size];
        if (CM_Get_DevNode_PropertyW(node, ref BusName, out uint type, buffer, ref size, 0) != 0 || type != DEVPROP_TYPE_STRING) return null;
        string name = System.Text.Encoding.Unicode.GetString(buffer, 0, (int)size).TrimEnd('\0').Trim();
        return name.Length > 0 ? name : null;
    }

    /// <summary>The instance id of the device's parent (an interface's USB device, a USB device's hub).</summary>
    public static string? Parent(string instanceId)
    {
        if (CM_Locate_DevNodeW(out uint node, instanceId, 0) != 0) return null;
        if (CM_Get_Parent(out uint parent, node, 0) != 0) return null;
        var buffer = new char[400];
        return CM_Get_Device_IDW(parent, buffer, buffer.Length, 0) == 0 ? new string(buffer).TrimEnd('\0') : null;
    }
}
