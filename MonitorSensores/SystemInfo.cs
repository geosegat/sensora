using System.Globalization;
using System.Diagnostics.Eventing.Reader;
using System.Management;
using System.Runtime.Intrinsics.X86;
using Microsoft.Win32;

namespace MonitorSensores;

/// <summary>One "label → value" line of a detail page; with IsHeader it is a sub-section title instead.</summary>
public sealed record InfoLine(string Label, string Value, bool IsHeader = false);

/// <summary>
/// Facts about the PC that don't change while the app runs (models, sizes, versions),
/// read once from WMI and the registry. Every query is optional: a missing value just leaves its line out.
/// </summary>
public sealed class SystemInfo
{
    private static CultureInfo PtBr => L.Culture;

    public string OsName { get; private set; } = "Windows";
    public DateTime? BootTime { get; private set; }

    public string CpuName { get; private set; } = "";
    public string CpuDetail { get; private set; } = "";
    public string RamSummary { get; private set; } = "";
    public string RamDetail { get; private set; } = "";
    public string BoardName { get; private set; } = "";
    public string BiosDetail { get; private set; } = "";
    public string GpuName { get; private set; } = "";
    public string GpuDetail { get; private set; } = "";

    public List<InfoLine> OsLines { get; } = [];
    public List<InfoLine> CpuLines { get; } = [];
    public List<InfoLine> RamLines { get; } = [];
    public List<InfoLine> BoardLines { get; } = [];
    public List<InfoLine> GpuLines { get; } = [];
    public List<InfoLine> DiskLines { get; } = [];
    public List<InfoLine> OpticalLines { get; } = [];
    public List<InfoLine> AudioLines { get; } = [];
    public List<InfoLine> PeripheralLines { get; } = [];
    public List<InfoLine> NetworkLines { get; } = [];

    public string OpticalSummary { get; private set; } = "Nenhuma unidade óptica";
    public string AudioSummary { get; private set; } = "";
    public string NetworkSummary { get; private set; } = "";
    /// <summary>How many times the laptop's battery went through a full charge; 0 when it doesn't tell.</summary>
    public int BatteryCycles { get; private set; }
    public string NetworkDetail { get; private set; } = "";

    /// <summary>Disk model → "224 GB · SSD · SATA", used to describe storage sensors.</summary>
    public Dictionary<string, string> DiskDetails { get; } = new(StringComparer.OrdinalIgnoreCase);
    /// <summary>Summary lines, like Speccy: "LG ULTRAWIDE (2560 × 1080 @ 60 Hz)", "240 GB KINGSTON SUV400S37240G (SATA · SSD)".</summary>
    public List<string> MonitorSummaries { get; } = [];
    public List<(string Model, string Text)> DiskSummaries { get; } = [];
    public string GpuMemory { get; private set; } = "";
    public string Resolution { get; private set; } = "";

    public static SystemInfo Load()
    {
        var info = new SystemInfo();
        Try(info.LoadOs);
        Try(info.LoadCpu);
        Try(info.LoadRam);
        Try(info.LoadBoard);
        Try(info.LoadGpu);
        Try(info.LoadMonitors);
        Try(info.LoadDisks);
        Try(info.LoadVolumes);
        Try(info.LoadOptical);
        Try(info.LoadAudio);
        Try(info.LoadPeripherals);
        Try(info.LoadNetwork);
        Try(info.LoadBattery);
        return info;
    }

    public string DiskDetailFor(string model) =>
        DiskDetails.FirstOrDefault(d => d.Key.Trim().Equals(model.Trim(), StringComparison.OrdinalIgnoreCase)).Value ?? "";

    private void LoadBattery()
    {
        foreach (var b in Query("SELECT CycleCount FROM BatteryCycleCount", @"root\WMI"))
            BatteryCycles = Math.Max(BatteryCycles, Convert.ToInt32(b["CycleCount"]));
    }

    // ---------- Sistema operacional ----------

    /// <summary>
    /// When the PC was really turned on. With Windows' Fast Startup, "Shut down" hibernates the system, so
    /// LastBootUpTime stays at the last full start, maybe days ago. Windows logs event 27 of Kernel-Boot every
    /// time the PC turns on, whatever the kind of start, so the newest one wins. Without the log, the full start stays.
    /// </summary>
    private static DateTime LastPowerOn(DateTime fullBoot)
    {
        try
        {
            var query = new EventLogQuery("System", PathType.LogName,
                "*[System[Provider[@Name='Microsoft-Windows-Kernel-Boot'] and (EventID=27)]]") { ReverseDirection = true };
            using var log = new EventLogReader(query);
            using EventRecord? last = log.ReadEvent();
            if (last?.TimeCreated is { } on && on > fullBoot && on <= DateTime.Now) return on;
        }
        catch (Exception)
        {
            // The log can be off, cleared or blocked.
        }
        return fullBoot;
    }

    private void LoadOs()
    {
        const string nt = @"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows NT\CurrentVersion";
        string? display = Registry.GetValue(nt, "DisplayVersion", null) as string;
        string? build = Registry.GetValue(nt, "CurrentBuild", null)?.ToString();
        object? ubr = Registry.GetValue(nt, "UBR", null);

        foreach (var os in Query("SELECT Caption, Version, OSArchitecture, InstallDate, LastBootUpTime, CSName, " +
                                 "TotalVisibleMemorySize, FreePhysicalMemory, TotalVirtualMemorySize, FreeVirtualMemory, " +
                                 "SystemDrive, WindowsDirectory, MUILanguages, Locale FROM Win32_OperatingSystem"))
        {
            string caption = (Str(os, "Caption") ?? "Windows").Replace("Microsoft ", "");
            OsName = Join(caption, display, build is null ? null : $"build {build}");
            if (Str(os, "LastBootUpTime") is { } boot) BootTime = LastPowerOn(ManagementDateTimeConverter.ToDateTime(boot));

            Header(OsLines, "Windows");
            Add(OsLines, "Edição", caption);
            Add(OsLines, "Versão", display);
            Add(OsLines, "Build", build is null ? null : ubr is null ? build : $"{build}.{ubr}");
            Add(OsLines, "Arquitetura", Str(os, "OSArchitecture"));
            Add(OsLines, "Idioma", (os["MUILanguages"] as string[])?.FirstOrDefault());
            Add(OsLines, "Instalado em", Date(Str(os, "InstallDate"), L.DateFormat + " HH:mm"));
            Add(OsLines, "Ligado desde", BootTime?.ToString(L.DateFormat + " HH:mm", PtBr));
            Add(OsLines, "Nome do computador", Str(os, "CSName"));
            Add(OsLines, "Pasta do Windows", Str(os, "WindowsDirectory"));

            Header(OsLines, "Memória do sistema");
            double totalKb = Num(os["TotalVisibleMemorySize"]), freeKb = Num(os["FreePhysicalMemory"]);
            double vTotalKb = Num(os["TotalVirtualMemorySize"]), vFreeKb = Num(os["FreeVirtualMemory"]);
            Add(OsLines, "Memória física", $"{Gb(freeKb * 1024)} livres de {Gb(totalKb * 1024)}");
            Add(OsLines, "Memória virtual", $"{Gb(vFreeKb * 1024)} livres de {Gb(vTotalKb * 1024)}");
        }

        foreach (var pf in Query("SELECT Name, AllocatedBaseSize, CurrentUsage FROM Win32_PageFileUsage"))
            Add(OsLines, "Arquivo de paginação", $"{Str(pf, "Name")} · {pf["AllocatedBaseSize"]} MB ({pf["CurrentUsage"]} MB em uso)");

        Header(OsLines, "Segurança");
        object? secureBoot = Registry.GetValue(@"HKEY_LOCAL_MACHINE\SYSTEM\CurrentControlSet\Control\SecureBoot\State", "UEFISecureBootEnabled", null);
        Add(OsLines, "Modo de inicialização", secureBoot is null ? "Legado (BIOS)" : "UEFI");
        Add(OsLines, "Secure Boot", secureBoot is null ? null : Convert.ToInt32(secureBoot) == 1 ? "Ligado" : "Desligado");
        object? hvci = Registry.GetValue(@"HKEY_LOCAL_MACHINE\SYSTEM\CurrentControlSet\Control\DeviceGuard\Scenarios\HypervisorEnforcedCodeIntegrity", "Enabled", null);
        Add(OsLines, "Integridade da memória", hvci is null ? null : Convert.ToInt32(hvci) == 1 ? "Ligada" : "Desligada");
        Try(() =>
        {
            foreach (var tpm in Query("SELECT SpecVersion, IsEnabled_InitialValue FROM Win32_Tpm", @"root\CIMV2\Security\MicrosoftTpm"))
                Add(OsLines, "TPM", $"Versão {(Str(tpm, "SpecVersion") ?? "").Split(',')[0].Trim()}");
        });
        foreach (var av in Query("SELECT displayName FROM AntiVirusProduct", @"root\SecurityCenter2"))
            Add(OsLines, "Antivírus", Str(av, "displayName"));
    }

    // ---------- Processador ----------

    private void LoadCpu()
    {
        foreach (var cpu in Query("SELECT Name, Manufacturer, Caption, NumberOfCores, NumberOfLogicalProcessors, MaxClockSpeed, " +
                                  "CurrentClockSpeed, L2CacheSize, L3CacheSize, SocketDesignation, AddressWidth, " +
                                  "VirtualizationFirmwareEnabled, ProcessorId, Revision FROM Win32_Processor"))
        {
            CpuName = (Str(cpu, "Name") ?? "").Trim();
            CpuDetail = $"{cpu["NumberOfCores"]} núcleos · {cpu["NumberOfLogicalProcessors"]} threads";

            Header(CpuLines, "Geral");
            Add(CpuLines, "Modelo", CpuName);
            Add(CpuLines, "Fabricante", Vendor(Str(cpu, "Manufacturer")));
            Add(CpuLines, "Família / modelo / stepping", FamilyModelStepping(Str(cpu, "Caption")));
            if (Str(cpu, "SocketDesignation") is { } socket && !socket.Equals("CPUSocket", StringComparison.OrdinalIgnoreCase))
                Add(CpuLines, "Soquete", socket);
            Add(CpuLines, "Núcleos", $"{cpu["NumberOfCores"]}");
            Add(CpuLines, "Threads", $"{cpu["NumberOfLogicalProcessors"]}");
            Add(CpuLines, "Arquitetura", $"{cpu["AddressWidth"]} bits");
            Add(CpuLines, "Virtualização", cpu["VirtualizationFirmwareEnabled"] is bool v ? (v ? "Ligada na BIOS" : "Desligada na BIOS") : null);
            Add(CpuLines, "ID do processador", Str(cpu, "ProcessorId"));

            Header(CpuLines, "Frequência");
            // Intel puts the rated base clock in the name ("@ 4.10GHz"); WMI's MaxClockSpeed is often off.
            int at = CpuName.LastIndexOf('@');
            Add(CpuLines, "Frequência base", at >= 0 ? CpuName[(at + 1)..].Trim().Replace("GHz", " GHz") : Mhz(cpu["MaxClockSpeed"]));
            Add(CpuLines, "Frequência agora (Windows)", Mhz(cpu["CurrentClockSpeed"]));

            Header(CpuLines, "Cache");
            foreach (var cache in Query("SELECT Purpose, InstalledSize, Level FROM Win32_CacheMemory"))
            {
                // Level: 3 = L1, 4 = L2, 5 = L3 (CIM numbering)
                string level = Convert.ToInt32(cache["Level"] ?? 0) switch { 3 => "L1", 4 => "L2", 5 => "L3", _ => "" };
                if (level == "L1") Add(CpuLines, "Cache L1 (total)", Kb(cache["InstalledSize"]));
            }
            Add(CpuLines, "Cache L2 (total)", Kb(cpu["L2CacheSize"]));
            Add(CpuLines, "Cache L3", Kb(cpu["L3CacheSize"]));
        }

        Header(CpuLines, "Instruções suportadas");
        var sets = new List<string>();
        if (Sse.IsSupported) sets.Add("SSE");
        if (Sse2.IsSupported) sets.Add("SSE2");
        if (Sse3.IsSupported) sets.Add("SSE3");
        if (Ssse3.IsSupported) sets.Add("SSSE3");
        if (Sse41.IsSupported) sets.Add("SSE4.1");
        if (Sse42.IsSupported) sets.Add("SSE4.2");
        if (Avx.IsSupported) sets.Add("AVX");
        if (Avx2.IsSupported) sets.Add("AVX2");
        if (Avx512F.IsSupported) sets.Add("AVX-512");
        if (Fma.IsSupported) sets.Add("FMA3");
        if (Aes.IsSupported) sets.Add("AES");
        if (Pclmulqdq.IsSupported) sets.Add("CLMUL");
        if (Bmi1.IsSupported) sets.Add("BMI1");
        if (Bmi2.IsSupported) sets.Add("BMI2");
        if (Popcnt.IsSupported) sets.Add("POPCNT");
        if (Lzcnt.IsSupported) sets.Add("LZCNT");
        if (X86Base.IsSupported) sets.Add("x86-64");
        Add(CpuLines, "Conjuntos", string.Join(", ", sets));
    }

    // ---------- Memória ----------

    private void LoadRam()
    {
        var sticks = Query("SELECT Capacity, Speed, ConfiguredClockSpeed, ConfiguredVoltage, SMBIOSMemoryType, PartNumber, " +
                           "Manufacturer, DeviceLocator, BankLabel, FormFactor, DataWidth FROM Win32_PhysicalMemory").ToList();
        if (sticks.Count == 0) return;

        double totalBytes = sticks.Sum(s => Num(s["Capacity"]));
        string type = MemoryType(sticks[0]["SMBIOSMemoryType"]);
        double configured = Num(sticks[0]["ConfiguredClockSpeed"]);

        RamSummary = $"{totalBytes / (1024d * 1024 * 1024):0} GB {type}".Trim();
        RamDetail = Join(configured > 0 ? $"{configured:0} MHz" : null, $"{sticks.Count} pente{(sticks.Count > 1 ? "s" : "")}");

        int slots = 0;
        double maxKb = 0;
        foreach (var array in Query("SELECT MemoryDevices, MaxCapacityEx, MaxCapacity FROM Win32_PhysicalMemoryArray"))
        {
            slots += Convert.ToInt32(array["MemoryDevices"] ?? 0);
            maxKb = Math.Max(maxKb, Num(array["MaxCapacityEx"]) is > 0 and var ex ? ex : Num(array["MaxCapacity"]));
        }

        Header(RamLines, "Slots");
        Add(RamLines, "Slots na placa", slots > 0 ? $"{slots}" : null);
        Add(RamLines, "Slots ocupados", $"{sticks.Count}");
        Add(RamLines, "Slots livres", slots > 0 ? $"{Math.Max(0, slots - sticks.Count)}" : null);
        Add(RamLines, "Máximo suportado", maxKb > 0 ? Gb(maxKb * 1024) : null);

        Header(RamLines, "Memória");
        Add(RamLines, "Tipo", type);
        Add(RamLines, "Tamanho total", Gb(totalBytes));
        Add(RamLines, "Canais", Channels(sticks.Select(s => Str(s, "DeviceLocator")).ToList()));
        Add(RamLines, "Velocidade efetiva", configured > 0 ? $"{configured:0} MT/s" : null);
        Add(RamLines, "Frequência DRAM", configured > 0 ? $"{configured / 2:0.0} MHz" : null);

        // Every slot on the board, empty ones included, in the order the firmware lists them.
        var slotList = MemorySlots();
        if (slotList.Count == 0)
            slotList = sticks.Select(s => (Str(s, "DeviceLocator") ?? "", true)).ToList();

        int i = 0;
        var unused = sticks.ToList();
        foreach (var (locator, populated) in slotList)
        {
            i++;
            var stick = populated
                ? unused.FirstOrDefault(s => string.Equals(Str(s, "DeviceLocator"), locator, StringComparison.OrdinalIgnoreCase)) ?? unused.FirstOrDefault()
                : null;
            if (stick is null)
            {
                Header(RamLines, $"Slot {i} · {locator} · vazio".Replace(" ·  ·", " ·"));
                Add(RamLines, "Estado", "Vazio, sem pente instalado");
                continue;
            }
            unused.Remove(stick);
            Header(RamLines, $"Slot {i} · {Str(stick, "DeviceLocator") ?? ""}".TrimEnd(' ', '·'));
            Add(RamLines, "Estado", "Ocupado");
            Add(RamLines, "Tamanho", Gb(Num(stick["Capacity"])));
            Add(RamLines, "Tipo", MemoryType(stick["SMBIOSMemoryType"]));
            Add(RamLines, "Fabricante", MemoryVendor(Str(stick, "Manufacturer")));
            Add(RamLines, "Modelo (part number)", Str(stick, "PartNumber")?.Trim());
            Add(RamLines, "Velocidade", Num(stick["ConfiguredClockSpeed"]) > 0 ? $"{stick["ConfiguredClockSpeed"]} MT/s" : null);
            Add(RamLines, "Voltagem", Num(stick["ConfiguredVoltage"]) > 0 ? $"{Num(stick["ConfiguredVoltage"]) / 1000:0.00} V" : null);
            Add(RamLines, "Formato", Convert.ToInt32(stick["FormFactor"] ?? 0) switch { 8 => "DIMM", 12 => "SO-DIMM", _ => null });
            Add(RamLines, "Banco", Str(stick, "BankLabel"));
        }
    }

    /// <summary>Memory slots from the SMBIOS table (type 17), including empty ones: (locator, has a stick).</summary>
    private static List<(string Locator, bool Populated)> MemorySlots()
    {
        var slots = new List<(string, bool)>();
        try
        {
            const uint RSMB = 0x52534D42;
            uint size = GetSystemFirmwareTable(RSMB, 0, null, 0);
            if (size == 0) return slots;
            var buffer = new byte[size];
            GetSystemFirmwareTable(RSMB, 0, buffer, size);

            int length = BitConverter.ToInt32(buffer, 4), pos = 8, end = Math.Min(buffer.Length, 8 + length);
            while (pos + 4 <= end)
            {
                byte type = buffer[pos], formatted = buffer[pos + 1];
                if (formatted < 4) break;
                // Strings follow the formatted area, each null-terminated, the set ending with a double null.
                var strings = new List<string>();
                int s = pos + formatted, next;
                if (s + 1 < end && buffer[s] == 0 && buffer[s + 1] == 0) next = s + 2;      // no strings
                else
                {
                    while (true)
                    {
                        int start = s;
                        while (s < end && buffer[s] != 0) s++;
                        strings.Add(System.Text.Encoding.ASCII.GetString(buffer, start, s - start));
                        s++;
                        if (s >= end || buffer[s] == 0) { next = s + 1; break; }
                    }
                }
                if (type == 17 && formatted >= 0x12)
                {
                    ushort sizeField = BitConverter.ToUInt16(buffer, pos + 0x0C);
                    int locatorIndex = buffer[pos + 0x10];
                    string locator = locatorIndex > 0 && locatorIndex <= strings.Count ? strings[locatorIndex - 1].Trim() : "";
                    slots.Add((locator, sizeField != 0 && sizeField != 0xFFFF));
                }
                if (type == 127) break;
                pos = next;
            }
        }
        catch { slots.Clear(); }
        return slots;
    }

    [System.Runtime.InteropServices.DllImport("kernel32.dll")]
    private static extern uint GetSystemFirmwareTable(uint provider, uint id, byte[]? buffer, uint size);

    // ---------- Unidades ópticas ----------

    private void LoadOptical()
    {
        var drives = Query("SELECT Name, Drive, MediaLoaded, Manufacturer, MediaType FROM Win32_CDROMDrive").ToList();
        if (drives.Count == 0)
        {
            Add(OpticalLines, "Unidades ópticas", "Nenhuma unidade óptica encontrada");
            return;
        }
        OpticalSummary = Str(drives[0], "Name") ?? "Unidade óptica";
        foreach (var d in drives)
        {
            Header(OpticalLines, Str(d, "Name") ?? "Unidade óptica");
            Add(OpticalLines, "Letra", Str(d, "Drive"));
            Add(OpticalLines, "Tipo", Str(d, "MediaType"));
            Add(OpticalLines, "Fabricante", Str(d, "Manufacturer"));
            Add(OpticalLines, "Disco inserido", d["MediaLoaded"] is bool loaded ? (loaded ? "Sim" : "Não") : null);
        }
    }

    // ---------- Áudio ----------

    private void LoadAudio()
    {
        var devices = Query("SELECT Name, Manufacturer, Status, PNPDeviceID FROM Win32_SoundDevice").ToList();
        if (devices.Count == 0)
        {
            Add(AudioLines, "Dispositivos de áudio", "Nenhum encontrado");
            return;
        }
        AudioSummary = Str(devices[0], "Name") ?? "";
        foreach (var d in devices)
        {
            Header(AudioLines, Str(d, "Name") ?? "Dispositivo de áudio");
            Add(AudioLines, "Fabricante", Str(d, "Manufacturer"));
            Add(AudioLines, "Estado", Str(d, "Status") == "OK" ? "Funcionando" : Str(d, "Status"));
            Add(AudioLines, "Conexão", Bus(Str(d, "PNPDeviceID")));
        }

        // Speakers, headsets and microphones Windows knows about.
        var endpoints = Query("SELECT Name, Status FROM Win32_PnPEntity WHERE PNPClass = 'AudioEndpoint'").ToList();
        if (endpoints.Count > 0)
        {
            Header(AudioLines, "Saídas e entradas");
            foreach (var e in endpoints)
                Add(AudioLines, Str(e, "Name") ?? "", Str(e, "Status") == "OK" ? "Conectado" : "Desconectado");
        }
    }

    // ---------- Periféricos ----------

    private void LoadPeripherals()
    {
        // Windows lists one "keyboard" per input interface: a gaming keyboard shows up twice (keys + media keys)
        // and a mouse with programmable buttons shows up as a keyboard too. Group the interfaces by the physical
        // device they belong to and name it the way the device names itself.
        var inputs = new List<(string Id, bool IsMouse)>();
        inputs.AddRange(Query("SELECT PNPDeviceID FROM Win32_Keyboard").Select(k => (Str(k, "PNPDeviceID") ?? "", false)));
        inputs.AddRange(Query("SELECT PNPDeviceID FROM Win32_PointingDevice").Select(m => (Str(m, "PNPDeviceID") ?? "", true)));

        var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var device in inputs.Where(x => x.Id.Length > 0).GroupBy(x => PhysicalDevice(x.Id), StringComparer.OrdinalIgnoreCase))
        {
            used.Add(device.Key);
            int keyboards = device.Count(x => !x.IsMouse), mice = device.Count(x => x.IsMouse);
            string name = DeviceProperties.ReportedName(device.Key) ?? (mice > 0 ? "Mouse" : "Teclado");
            bool wireless = IsWireless(name);
            string kind = mice > 0 ? "Mouse" : "Teclado";

            var functions = new List<string>();
            if (mice > 0) functions.Add("movimento e cliques");
            if (mice > 0 && keyboards > 0) functions.Add("botões programáveis (macros)");
            if (mice == 0) functions.Add("teclas");
            if (mice == 0 && keyboards > 1) functions.Add("teclas de mídia e atalhos");

            Header(PeripheralLines, name);
            Add(PeripheralLines, "Tipo", kind);
            Add(PeripheralLines, "Conexão", wireless ? "Sem fio (receptor USB 2.4 GHz)" : Bus(device.Key) == "USB" ? "Com fio (USB)" : Bus(device.Key));
            Add(PeripheralLines, "Fabricante", UsbVendor(device.Key));
            Add(PeripheralLines, "Funções", string.Join(", ", functions));
            if (mice > 0 && keyboards > 0)
                Add(PeripheralLines, "Observação", "Também aparece no Windows como teclado, por causa dos botões extras");
            Add(PeripheralLines, "Identificação", UsbIds(device.Key));
        }

        // Other things plugged into USB: RGB controllers, headsets, controllers, card readers…
        var others = Query("SELECT DeviceID, Name, PNPClass FROM Win32_PnPEntity WHERE DeviceID LIKE 'USB\\\\VID%'")
            .Select(o => (Id: Str(o, "DeviceID") ?? "", Name: Str(o, "Name") ?? "", Class: Str(o, "PNPClass") ?? ""))
            .Where(o => !o.Id.Contains("&MI_", StringComparison.OrdinalIgnoreCase) && !used.Contains(o.Id))
            .Where(o => !o.Name.Contains("Hub", StringComparison.OrdinalIgnoreCase) && !o.Name.Contains("Root", StringComparison.OrdinalIgnoreCase))
            .ToList();
        if (others.Count > 0)
        {
            Header(PeripheralLines, "Outros dispositivos USB");
            foreach (var o in others)
            {
                string name = DeviceProperties.ReportedName(o.Id) ?? o.Name;
                Add(PeripheralLines, name, Join(UsbKind(o.Class, name), UsbVendor(o.Id)));
            }
        }

        var cameras = Query("SELECT Name, Manufacturer FROM Win32_PnPEntity WHERE PNPClass = 'Camera' OR PNPClass = 'Image'").ToList();
        foreach (var c in cameras)
        {
            Header(PeripheralLines, Str(c, "Name") ?? "Câmera");
            Add(PeripheralLines, "Tipo", "Câmera");
            Add(PeripheralLines, "Fabricante", Str(c, "Manufacturer"));
        }

        var printers = Query("SELECT Name, Default, PortName, WorkOffline FROM Win32_Printer").ToList();
        if (printers.Count > 0)
        {
            Header(PeripheralLines, "Impressoras");
            foreach (var p in printers)
                Add(PeripheralLines, Str(p, "Name") ?? "", Join(p["Default"] is true ? "Padrão" : null, Str(p, "PortName")));
        }

        var bluetooth = Query("SELECT Name FROM Win32_PnPEntity WHERE PNPClass = 'Bluetooth'")
            .Select(b => Str(b, "Name")).Where(n => n is not null && !n.Contains("Enumerator") && !n.Contains("RFCOMM")).Distinct().ToList();
        if (bluetooth.Count > 0)
        {
            Header(PeripheralLines, "Bluetooth");
            foreach (var name in bluetooth)
                Add(PeripheralLines, name!, "Pareado");
        }
    }

    // ---------- Rede ----------

    private void LoadNetwork()
    {
        var configs = Query("SELECT Index, IPAddress, IPSubnet, DefaultIPGateway, DNSServerSearchOrder, DHCPEnabled FROM Win32_NetworkAdapterConfiguration WHERE IPEnabled = TRUE")
            .ToDictionary(c => Convert.ToUInt32(c["Index"] ?? 0u));
        var adapters = Query("SELECT Index, Name, Manufacturer, MACAddress, Speed, NetConnectionID, NetConnectionStatus, AdapterType FROM Win32_NetworkAdapter WHERE PhysicalAdapter = TRUE")
            .OrderByDescending(a => Convert.ToInt32(a["NetConnectionStatus"] ?? 0) == 2).ToList();

        foreach (var a in adapters)
        {
            uint index = Convert.ToUInt32(a["Index"] ?? 0u);
            bool connected = Convert.ToInt32(a["NetConnectionStatus"] ?? 0) == 2;
            configs.TryGetValue(index, out var cfg);
            string name = Str(a, "Name") ?? "Adaptador de rede";
            string? ip = cfg?["IPAddress"] is string[] ips ? ips.FirstOrDefault(x => x.Contains('.')) : null;

            if (connected && NetworkSummary.Length == 0)
            {
                NetworkSummary = name;
                NetworkDetail = Join(Str(a, "NetConnectionID"), ip, Speed(a["Speed"]));
            }

            Header(NetworkLines, name);
            Add(NetworkLines, "Conexão", Str(a, "NetConnectionID"));
            Add(NetworkLines, "Estado", connected ? "Conectado" : "Desconectado");
            Add(NetworkLines, "Fabricante", Str(a, "Manufacturer"));
            Add(NetworkLines, "Velocidade", connected ? Speed(a["Speed"]) : null);
            Add(NetworkLines, "Endereço MAC", Str(a, "MACAddress"));
            if (cfg is null) continue;
            Add(NetworkLines, "IP", ip);
            Add(NetworkLines, "Máscara", cfg["IPSubnet"] is string[] masks ? masks.FirstOrDefault(x => x.Contains('.')) : null);
            Add(NetworkLines, "Gateway", cfg["DefaultIPGateway"] is string[] gw ? string.Join(", ", gw) : null);
            Add(NetworkLines, "DNS", cfg["DNSServerSearchOrder"] is string[] dns ? string.Join(", ", dns) : null);
            Add(NetworkLines, "DHCP", cfg["DHCPEnabled"] is bool dhcp ? (dhcp ? "Ligado" : "Desligado") : null);
        }
        if (adapters.Count == 0) Add(NetworkLines, "Adaptadores de rede", "Nenhum encontrado");
    }

    /// <summary>The USB device an input interface belongs to ("USB\VID_258A&amp;PID_002A\…"), walking up from HID collections.</summary>
    private static string PhysicalDevice(string id)
    {
        string current = id;
        for (int i = 0; i < 4; i++)
        {
            bool isInterface = current.StartsWith("HID\\", StringComparison.OrdinalIgnoreCase) || current.Contains("&MI_", StringComparison.OrdinalIgnoreCase);
            if (!isInterface) return current;
            if (DeviceProperties.Parent(current) is not { } parent) break;
            current = parent;
        }
        return current;
    }

    private static bool IsWireless(string name) =>
        new[] { "wireless", "2.4g", "receiver", "dongle", "unifying", "lightspeed", "nano" }
            .Any(w => name.Contains(w, StringComparison.OrdinalIgnoreCase));

    private static (string? Vid, string? Pid) Ids(string id)
    {
        var m = System.Text.RegularExpressions.Regex.Match(id, @"VID_([0-9A-F]{4})&PID_([0-9A-F]{4})", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        return m.Success ? (m.Groups[1].Value.ToUpperInvariant(), m.Groups[2].Value.ToUpperInvariant()) : (null, null);
    }

    private static string? UsbIds(string id) => Ids(id) is ({ } vid, { } pid) ? $"VID {vid} · PID {pid}" : null;

    // USB vendor ids of common peripheral makers (from the public USB ID list).
    private static readonly Dictionary<string, string> Vendors = new()
    {
        ["046D"] = "Logitech", ["1532"] = "Razer", ["1B1C"] = "Corsair", ["1038"] = "SteelSeries", ["0951"] = "HyperX (Kingston)",
        ["03F0"] = "HP / HyperX", ["045E"] = "Microsoft", ["0B05"] = "ASUS", ["413C"] = "Dell", ["17EF"] = "Lenovo",
        ["05AC"] = "Apple", ["054C"] = "Sony", ["057E"] = "Nintendo", ["258A"] = "Sinowealth (usado por Redragon, T-Dagger e outras)",
        ["1D57"] = "Xenta (receptor genérico)", ["26CE"] = "ASRock", ["0BDA"] = "Realtek", ["8087"] = "Intel", ["04D9"] = "Holtek",
        ["1B3F"] = "Generalplus", ["0C45"] = "Microdia", ["093A"] = "Pixart", ["25A7"] = "Areson", ["3151"] = "YICHIP",
        ["1A2C"] = "China Resource Semico", ["0458"] = "Genius (KYE)", ["04F2"] = "Chicony", ["1044"] = "Chu Yuen (Gigabyte)",
        ["1462"] = "MSI", ["0D8C"] = "C-Media (áudio USB)", ["1E7D"] = "ROCCAT", ["3434"] = "Keychron", ["0E8D"] = "MediaTek",
        ["2DC8"] = "8BitDo", ["0079"] = "DragonRise (controle genérico)", ["046A"] = "Cherry", ["1915"] = "Nordic (receptor sem fio)",
    };

    private static string? UsbVendor(string id) => Ids(id).Vid is { } vid && Vendors.TryGetValue(vid, out var name) ? name : null;

    private static string UsbKind(string pnpClass, string name) => pnpClass switch
    {
        "Media" or "AudioEndpoint" => "Áudio",
        "Camera" or "Image" => "Câmera",
        "DiskDrive" or "WPD" or "SCSIAdapter" => "Armazenamento",
        "Bluetooth" => "Bluetooth",
        "Net" => "Rede",
        "XnaComposite" or "XboxComposite" => "Controle de videogame",
        "HIDClass" when name.Contains("LED", StringComparison.OrdinalIgnoreCase) || name.Contains("RGB", StringComparison.OrdinalIgnoreCase) => "Controle de luzes RGB",
        "HIDClass" => "Dispositivo de entrada (HID)",
        _ => "Dispositivo USB",
    };

    private static string? Speed(object? bitsPerSecond) => Num(bitsPerSecond) switch
    {
        <= 0 => null,
        >= 1e9 and var s => $"{s / 1e9:0.#} Gbps",
        var s => $"{s / 1e6:0} Mbps",
    };

    /// <summary>"USB", "Bluetooth", "PCI"… from a Plug and Play device ID.</summary>
    private static string? Bus(string? pnpId) => pnpId?.Split('\\')[0].ToUpperInvariant() switch
    {
        null => null,
        "USB" or "HID" => "USB",
        "BTHENUM" or "BTHLE" or "BTHLEDEVICE" or "BTHHFENUM" => "Bluetooth",
        "PCI" or "HDAUDIO" => "Interna (PCI)",
        "ACPI" => "PS/2 ou interna",
        "SWD" => "Software",
        var other => other,
    };
    // ---------- Placa-mãe ----------

    private void LoadBoard()
    {
        Header(BoardLines, "Placa-mãe");
        foreach (var board in Query("SELECT Manufacturer, Product, Version FROM Win32_BaseBoard"))
        {
            BoardName = $"{Str(board, "Manufacturer")} {Str(board, "Product")}".Trim();
            Add(BoardLines, "Fabricante", Str(board, "Manufacturer"));
            Add(BoardLines, "Modelo", Str(board, "Product"));
            Add(BoardLines, "Revisão", Str(board, "Version"));
        }

        foreach (var chip in Query("SELECT Name FROM Win32_PnPEntity WHERE Name LIKE '%LPC%' OR Name LIKE '%eSPI%' OR Name LIKE '%FCH%'"))
        {
            Add(BoardLines, "Chipset", Str(chip, "Name")?.Replace(" Controller", "").Replace("(R)", ""));
            break;
        }

        Header(BoardLines, "BIOS");
        foreach (var bios in Query("SELECT Manufacturer, SMBIOSBIOSVersion, ReleaseDate, SMBIOSMajorVersion, SMBIOSMinorVersion FROM Win32_BIOS"))
        {
            string? date = Date(Str(bios, "ReleaseDate"), L.DateFormat);
            BiosDetail = $"BIOS {Str(bios, "SMBIOSBIOSVersion")} {(date is null ? "" : L.English ? $"· {date}" : $"de {date}")}".Trim();
            Add(BoardLines, "Fabricante", Str(bios, "Manufacturer"));
            Add(BoardLines, "Versão", Str(bios, "SMBIOSBIOSVersion"));
            Add(BoardLines, "Data", date);
            Add(BoardLines, "Versão SMBIOS", $"{bios["SMBIOSMajorVersion"]}.{bios["SMBIOSMinorVersion"]}");
        }

        var slots = Query("SELECT SlotDesignation, CurrentUsage FROM Win32_SystemSlot").ToList();
        if (slots.Count > 0)
        {
            Header(BoardLines, "Slots PCI Express");
            foreach (var slot in slots)
                Add(BoardLines, Str(slot, "SlotDesignation") ?? "Slot",
                    Convert.ToInt32(slot["CurrentUsage"] ?? 0) switch { 3 => "Em uso", 4 => "Livre", _ => "Desconhecido" });
        }

        var usb = Query("SELECT Name FROM Win32_USBController").Select(u => Str(u, "Name")).Where(n => n is not null).ToList();
        var audio = Query("SELECT Name FROM Win32_SoundDevice").Select(a => Str(a, "Name")).Where(n => n is not null).Distinct().ToList();
        var net = Query("SELECT Name FROM Win32_NetworkAdapter WHERE PhysicalAdapter = TRUE AND PNPDeviceID LIKE 'PCI%'")
            .Select(n => Str(n, "Name")).Where(n => n is not null).ToList();
        if (usb.Count + audio.Count + net.Count > 0)
        {
            Header(BoardLines, "Dispositivos da placa");
            foreach (var n in usb) Add(BoardLines, "USB", n);
            foreach (var n in audio) Add(BoardLines, "Áudio", n);
            foreach (var n in net) Add(BoardLines, "Rede", n);
        }
    }

    // ---------- Placa de vídeo ----------

    private void LoadGpu()
    {
        var vram = VideoMemoryFromRegistry();
        foreach (var gpu in Query("SELECT Name, AdapterCompatibility, DriverVersion, DriverDate, VideoProcessor, AdapterRAM, " +
                                  "CurrentHorizontalResolution, CurrentVerticalResolution, CurrentRefreshRate, CurrentBitsPerPixel, " +
                                  "PNPDeviceID, VideoModeDescription FROM Win32_VideoController"))
        {
            string name = Str(gpu, "Name") ?? "";
            if (name.Contains("Basic Display") || name.Contains("Remote")) continue;

            if (GpuName == "")
            {
                GpuName = name;
                GpuDetail = $"Driver {Str(gpu, "DriverVersion")}";
            }

            // AdapterRAM is a 32-bit field and tops out at 4 GB, so prefer the driver's own figure.
            double bytes = vram.TryGetValue(name, out double regBytes) ? regBytes : Num(gpu["AdapterRAM"]);
            if (GpuName == name && GpuMemory == "" && bytes > 0) GpuMemory = Gb(bytes);
            if (Resolution == "" && gpu["CurrentHorizontalResolution"] is { } rw)
                Resolution = $"{rw} × {gpu["CurrentVerticalResolution"]} @ {gpu["CurrentRefreshRate"]} Hz";
            string pnp = Str(gpu, "PNPDeviceID") ?? "";

            Header(GpuLines, name);
            Add(GpuLines, "Fabricante", Str(gpu, "AdapterCompatibility"));
            Add(GpuLines, "Chip", Str(gpu, "VideoProcessor"));
            Add(GpuLines, "Memória de vídeo", bytes > 0 ? Gb(bytes) : null);
            Add(GpuLines, "Driver", Str(gpu, "DriverVersion"));
            Add(GpuLines, "Data do driver", Date(Str(gpu, "DriverDate"), L.DateFormat));
            Add(GpuLines, "ID do dispositivo", PciIds(pnp));
            if (gpu["CurrentHorizontalResolution"] is { } w)
            {
                Add(GpuLines, "Resolução atual", $"{w} × {gpu["CurrentVerticalResolution"]}");
                Add(GpuLines, "Taxa de atualização", $"{gpu["CurrentRefreshRate"]} Hz");
                Add(GpuLines, "Profundidade de cor", $"{gpu["CurrentBitsPerPixel"]} bits");
            }
        }
    }

    private void LoadMonitors()
    {
        var sizes = new Dictionary<string, string>();
        foreach (var p in Query("SELECT InstanceName, MaxHorizontalImageSize, MaxVerticalImageSize FROM WmiMonitorBasicDisplayParams", @"root\wmi"))
        {
            double wCm = Num(p["MaxHorizontalImageSize"]), hCm = Num(p["MaxVerticalImageSize"]);
            if (wCm > 0 && hCm > 0)
                sizes[Str(p, "InstanceName") ?? ""] = $"{Math.Sqrt(wCm * wCm + hCm * hCm) / 2.54:0.#}\"";
        }

        int i = 0;
        foreach (var m in Query("SELECT InstanceName, UserFriendlyName, ManufacturerName, YearOfManufacture, WeekOfManufacture FROM WmiMonitorID", @"root\wmi"))
        {
            i++;
            string name = Text(m["UserFriendlyName"]) ?? "Monitor";
            MonitorSummaries.Add(name);
            Header(GpuLines, $"Monitor {i} · {name}");
            Add(GpuLines, "Fabricante (código)", Text(m["ManufacturerName"]));
            Add(GpuLines, "Tamanho", sizes.GetValueOrDefault(Str(m, "InstanceName") ?? ""));
            Add(GpuLines, "Fabricado em", Num(m["YearOfManufacture"]) > 0 ? (L.English ? $"week {m["WeekOfManufacture"]}, {m["YearOfManufacture"]}" : $"semana {m["WeekOfManufacture"]} de {m["YearOfManufacture"]}") : null);
        }
    }

    // ---------- Armazenamento ----------

    private void LoadDisks()
    {
        const string storage = @"root\Microsoft\Windows\Storage";
        foreach (var disk in Query("SELECT ObjectId, FriendlyName, Size, MediaType, BusType, FirmwareVersion, HealthStatus, SpindleSpeed, " +
                                   "LogicalSectorSize, PhysicalSectorSize FROM MSFT_PhysicalDisk", storage))
        {
            string model = Str(disk, "FriendlyName") ?? "Disco";
            double bytes = Num(disk["Size"]);
            string media = Convert.ToInt32(disk["MediaType"] ?? 0) switch { 3 => L.English ? "HDD" : "HD", 4 => "SSD", _ => "" };
            string bus = Convert.ToInt32(disk["BusType"] ?? 0) switch { 7 => "USB", 11 => "SATA", 17 => "NVMe", 8 => "RAID", _ => "" };
            string size = bytes >= 1e12 ? $"{bytes / 1e12:0.#} TB" : $"{bytes / 1e9:0} GB";
            string? health = Convert.ToInt32(disk["HealthStatus"] ?? 5) switch { 0 => "Saúde boa", 1 => "Saúde: atenção", 2 => "Saúde ruim", _ => null };
            DiskDetails[model] = Join(size, media, bus, health);
            DiskSummaries.Add((model, $"{size} {model.Trim()} ({Join(bus, media)})"));

            // SMART-based counters (wear, hours on, errors). Windows only hands them to administrators.
            ManagementBaseObject? smart = null;
            try
            {
                string id = (Str(disk, "ObjectId") ?? "").Replace("\\", "\\\\").Replace("\"", "\\\"");
                smart = Query($"ASSOCIATORS OF {{MSFT_PhysicalDisk.ObjectId=\"{id}\"}} WHERE AssocClass = MSFT_PhysicalDiskToStorageReliabilityCounter", storage)
                    .FirstOrDefault();
            }
            catch { /* not elevated or not supported by the drive */ }

            Header(DiskLines, model);
            Add(DiskLines, "Capacidade", $"{size} ({Gb(bytes)} no Windows)");
            Add(DiskLines, "Tipo", media);
            Add(DiskLines, "Conexão", bus);
            Add(DiskLines, "Firmware", Str(disk, "FirmwareVersion")?.Trim());
            Add(DiskLines, "Rotação", Num(disk["SpindleSpeed"]) is > 0 and < 100000 and var rpm ? $"{rpm:0} RPM" : null);
            Add(DiskLines, "Setor lógico / físico", $"{disk["LogicalSectorSize"]} / {disk["PhysicalSectorSize"]} bytes");
            Add(DiskLines, "Saúde (Windows)", Convert.ToInt32(disk["HealthStatus"] ?? 5) switch
            {
                0 => "Boa", 1 => "Atenção", 2 => "Ruim", _ => null,
            });
            if (smart is not null) AddDiskHealth(smart, media == "SSD");
        }
    }

    private void AddDiskHealth(ManagementBaseObject s, bool ssd)
    {
        double? Val(string p) => s[p] is null ? null : Num(s[p]);

        // Wear is the share of rated life already used (SSDs); 0 often means "not reported".
        if (ssd && Val("Wear") is double wear and > 0 and <= 100)
            Add(DiskLines, "Vida útil restante", $"{100 - wear:0}%");
        if (Val("PowerOnHours") is double hours and > 0)
        {
            double days = hours / 24;
            string span = days >= 365 ? $"{days / 365:0.#} anos" : days >= 30 ? $"{days / 30:0} meses" : $"{days:0} dias";
            Add(DiskLines, "Tempo ligado", $"{hours.ToString("N0", PtBr)} horas (cerca de {span})");
        }
        if (Val("StartStopCycleCount") is double cycles and > 0)
            Add(DiskLines, "Vezes ligado", cycles.ToString("N0", PtBr));
        if (Val("TemperatureMax") is double tmax and > 0 and < 120)
            Add(DiskLines, "Temperatura máxima registrada", L.Temp(tmax));
        double read = Val("ReadErrorsUncorrected") ?? 0, write = Val("WriteErrorsUncorrected") ?? 0;
        if (s["ReadErrorsUncorrected"] is not null || s["WriteErrorsUncorrected"] is not null)
            Add(DiskLines, "Erros não corrigidos", read + write == 0 ? "Nenhum" : $"{read:0} de leitura · {write:0} de escrita");
    }

    private void LoadVolumes()
    {
        var volumes = Query("SELECT DeviceID, VolumeName, FileSystem, Size, FreeSpace FROM Win32_LogicalDisk WHERE DriveType = 3").ToList();
        if (volumes.Count == 0) return;

        Header(DiskLines, "Partições");
        foreach (var v in volumes)
        {
            double size = Num(v["Size"]), free = Num(v["FreeSpace"]);
            string label = Str(v, "VolumeName") is { Length: > 0 } n ? $"{Str(v, "DeviceID")} ({n})" : Str(v, "DeviceID") ?? "";
            int usedPct = size > 0 ? (int)Math.Round(100 * (1 - free / size)) : 0;
            Add(DiskLines, label, $"{Gb(free)} livres de {Gb(size)} · {usedPct}% usado · {Str(v, "FileSystem")}");
        }
    }

    // ---------- helpers ----------

    private static void Header(List<InfoLine> list, string title) => list.Add(new(L.T(title), "", IsHeader: true));

    private static void Add(List<InfoLine> list, string label, string? value)
    {
        if (!string.IsNullOrWhiteSpace(value)) list.Add(new(L.T(label), L.T(value.Trim())));
    }

    private static string Join(params string?[] parts) => string.Join(" · ", parts.Where(p => !string.IsNullOrWhiteSpace(p)));

    private static double Num(object? o)
    {
        try { return o is null ? 0 : Convert.ToDouble(o, CultureInfo.InvariantCulture); }
        catch { return 0; }
    }

    private static string Gb(double bytes) =>
        bytes >= 1024d * 1024 * 1024
            ? $"{(bytes / (1024d * 1024 * 1024)).ToString("0.#", PtBr)} GB"
            : $"{(bytes / (1024d * 1024)).ToString("0", PtBr)} MB";

    private static string? Kb(object? kb) => Num(kb) switch
    {
        <= 0 => null,
        >= 1024 and var v => $"{(v / 1024).ToString("0.#", PtBr)} MB",
        var v => $"{v:0} KB",
    };

    private static string? Mhz(object? mhz) => Num(mhz) > 0 ? $"{Num(mhz):0} MHz" : null;

    private static string? Date(string? wmi, string format)
    {
        if (string.IsNullOrEmpty(wmi)) return null;
        try { return ManagementDateTimeConverter.ToDateTime(wmi).ToString(format, PtBr); }
        catch { return null; }
    }

    /// <summary>WMI monitor strings come as arrays of UInt16 character codes, zero-padded.</summary>
    private static string? Text(object? codes) => codes is ushort[] arr
        ? new string(arr.TakeWhile(c => c != 0).Select(c => (char)c).ToArray()).Trim() is { Length: > 0 } s ? s : null
        : null;

    private static string? Vendor(string? raw) => raw switch
    {
        "GenuineIntel" => "Intel",
        "AuthenticAMD" => "AMD",
        _ => raw,
    };

    private static string? FamilyModelStepping(string? caption)
    {
        // "Intel64 Family 6 Model 165 Stepping 5"
        if (caption is null) return null;
        var parts = caption.Split(' ');
        string? Get(string key) { int i = Array.IndexOf(parts, key); return i >= 0 && i + 1 < parts.Length ? parts[i + 1] : null; }
        string? f = Get("Family"), m = Get("Model"), s = Get("Stepping");
        if (f is null || m is null) return caption;
        string hex(string d) => int.TryParse(d, out int n) ? $"{n:X}" : d;
        return $"{hex(f)}h / {hex(m)}h / {s}";
    }

    /// <summary>Reads the channel letter from locators like "ChannelB-DIMM0".</summary>
    private static string? Channels(List<string?> locators)
    {
        var channels = locators
            .Select(l => l is not null && l.StartsWith("Channel", StringComparison.OrdinalIgnoreCase) && l.Length > 7 ? l[7].ToString().ToUpperInvariant() : null)
            .ToList();
        if (channels.Any(c => c is null)) return locators.Count == 1 ? "Single channel" : null;
        var distinct = channels.Distinct().ToList();
        return distinct.Count >= 2
            ? $"Dual channel (canais {string.Join(L.English ? " and " : " e ", distinct)})"
            : locators.Count >= 2
                ? $"Single channel: os {locators.Count} pentes estão no canal {distinct[0]}"
                : "Single channel";
    }

    private static string MemoryType(object? smbios) => Convert.ToInt32(smbios ?? 0) switch
    {
        20 => "DDR", 21 => "DDR2", 24 => "DDR3", 26 => "DDR4", 34 => "DDR5", 35 => "LPDDR5", _ => "",
    };

    /// <summary>Many sticks report a JEDEC id instead of a name; map the common ones.</summary>
    private static string? MemoryVendor(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return null;
        string id = raw.Trim().ToUpperInvariant();
        return id switch
        {
            "029E" or "9E" => "Corsair",
            "04CD" or "CD" => "G.Skill",
            "859B" or "9B" => "Crucial",
            "802C" or "2C" or "2C00" => "Micron",
            "80CE" or "CE00" or "CE" => "Samsung",
            "80AD" or "AD00" or "AD" => "SK Hynix",
            "0198" or "98" or "9801" => "Kingston",
            "04CB" or "CB" => "ADATA",
            "0B4F" or "4F" => "Transcend",
            "830B" or "0B" => "Nanya",
            "053D" or "3D" => "Team Group",
            _ => raw.Trim(),
        };
    }

    private static string? PciIds(string pnp)
    {
        // PCI\VEN_10DE&DEV_1F08&SUBSYS_...  →  10DE:1F08
        int v = pnp.IndexOf("VEN_", StringComparison.Ordinal), d = pnp.IndexOf("DEV_", StringComparison.Ordinal);
        return v >= 0 && d >= 0 && pnp.Length >= d + 8 ? $"{pnp.Substring(v + 4, 4)}:{pnp.Substring(d + 4, 4)}" : null;
    }

    /// <summary>Real VRAM size per adapter name, from the display driver's registry key.</summary>
    private static Dictionary<string, double> VideoMemoryFromRegistry()
    {
        var result = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
        using var cls = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\Class\{4d36e968-e325-11ce-bfc1-08002be10318}");
        if (cls is null) return result;
        foreach (string sub in cls.GetSubKeyNames().Where(n => n.All(char.IsDigit)))
        {
            using var key = cls.OpenSubKey(sub);
            if (key?.GetValue("DriverDesc") is string desc && key.GetValue("HardwareInformation.qwMemorySize") is long size)
                result[desc] = size;
        }
        return result;
    }

    private static IEnumerable<ManagementBaseObject> Query(string wql, string scope = @"root\cimv2")
    {
        try
        {
            using var searcher = new ManagementObjectSearcher(scope, wql);
            return searcher.Get().Cast<ManagementBaseObject>().ToList();
        }
        catch (Exception)
        {
            return []; // missing class or namespace on this PC
        }
    }

    private static string? Str(ManagementBaseObject o, string property)
    {
        try { return o[property]?.ToString(); }
        catch (ManagementException) { return null; }
    }

    private static void Try(Action load)
    {
        try { load(); }
        catch (Exception) { /* one missing WMI class shouldn't hide the rest */ }
    }
}
