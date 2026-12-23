using LibreHardwareMonitor.Hardware;
using Forms = System.Windows.Forms;

namespace MonitorSensores;

/// <summary>The laptop's battery in plain words: how much of it is left compared with a new one, and what the PC is using.</summary>
public static class Battery
{
    private static float? Value(HardwareReading battery, SensorType type, Func<string, bool> name) =>
        battery.Sensors.FirstOrDefault(s => s.Type == type && name(s.Name) && s.Value is not null)?.Value;

    private static float? Value(HardwareReading battery, SensorType type, string name) => Value(battery, type, n => n == name);

    /// <summary>% of the capacity it had when new, or null when the battery doesn't tell. A new one can hold a bit over 100%.</summary>
    public static double? Health(HardwareReading battery) =>
        Value(battery, SensorType.Energy, "Designed Capacity") is float design and > 0 && Value(battery, SensorType.Energy, "Fully-Charged Capacity") is float full and > 0
            ? Math.Min(100, full / (double)design * 100) : null;

    private static string Wh(float milliwattHours) => (milliwattHours / 1000).ToString("0.0", L.Culture) + " Wh";

    /// <summary>What changes over months: health, charge cycles.</summary>
    public static List<InfoLine> Lines(IReadOnlyList<HardwareReading> batteries, int cycles)
    {
        var lines = new List<InfoLine>();
        foreach (HardwareReading battery in batteries)
        {
            if (batteries.Count > 1) lines.Add(new(battery.Name.Trim(), "", true));
            if (Health(battery) is double health)
            {
                lines.Add(new(L.T("Saúde"), $"{health.ToString("0", L.Culture)} % ({L.T(Verdict(health))})"));
                lines.Add(new(L.T("Quando era nova segurava"), Wh(Value(battery, SensorType.Energy, "Designed Capacity")!.Value)));
                lines.Add(new(L.T("Hoje segura"), Wh(Value(battery, SensorType.Energy, "Fully-Charged Capacity")!.Value)));
            }
            // Windows gives a single count, so it is only shown when it is clear whose it is.
            if (cycles > 0 && batteries.Count == 1) lines.Add(new(L.T("Ciclos de carga"), cycles.ToString(L.Culture)));
        }
        return lines;
    }

    private static string Verdict(double health) => health >= 80 ? "boa" : health >= 60 ? "gasta, já dura menos que antes" : "fraca, vale pensar em trocar";

    /// <summary>What changes all the time: charge, what the PC is using, time left.</summary>
    public static IEnumerable<(string Key, string Name, Reading Reading)> Rows(HardwareReading battery)
    {
        bool plugged = Forms.SystemInformation.PowerStatus.PowerLineStatus == Forms.PowerLineStatus.Online;
        float? charging = Value(battery, SensorType.Power, "Charge Rate"), discharging = Value(battery, SensorType.Power, "Discharge Rate");
        static Reading Text(string text) => new(text, null, HeatLevel.None);
        static string Watts(float w) => w.ToString("0.0", L.Culture) + " W";

        if (Value(battery, SensorType.Level, "Charge Level") is float level)
            yield return ("battery-level", L.T("Carga"), Text($"{level.ToString("0", L.Culture)} %"));
        yield return ("battery-state", L.T("Situação"), Text(L.T(
            !plugged ? "Fora da tomada" : charging > 0 ? "Na tomada, carregando" : discharging > 0 ? "Na tomada, mas o carregador não dá conta" : "Na tomada")));

        // Only on battery everything the PC uses goes through it.
        yield return ("battery-use", L.T("O PC está gastando"), Text(!plugged && discharging > 0 ? Watts(discharging.Value)
            : plugged ? L.T("só dá pra medir fora da tomada") : "—"));
        if (charging > 0) yield return ("battery-charge", L.T("Entrando na bateria"), Text(Watts(charging.Value)));
        if (plugged && discharging > 0) yield return ("battery-drain", L.T("Saindo da bateria"), Text(Watts(discharging.Value)));
        if (!plugged && Value(battery, SensorType.TimeSpan, n => n.StartsWith("Remaining Time")) is float seconds and > 0)
            yield return ("battery-time", L.T("Ainda dura"), Text((L.English ? "about " : "cerca de ") + L.Duration(seconds)));
    }

    /// <summary>"56 % de carga · gastando 15,8 W", next to the battery on the summary.</summary>
    public static string Now(HardwareReading battery)
    {
        var parts = new List<string>();
        if (Value(battery, SensorType.Level, "Charge Level") is float level) parts.Add($"{level.ToString("0", L.Culture)} % {(L.English ? "charged" : "de carga")}");
        bool plugged = Forms.SystemInformation.PowerStatus.PowerLineStatus == Forms.PowerLineStatus.Online;
        if (!plugged && Value(battery, SensorType.Power, "Discharge Rate") is float use and > 0)
            parts.Add((L.English ? "using " : "gastando ") + use.ToString("0.0", L.Culture) + " W");
        else if (plugged) parts.Add(L.T("na tomada"));
        return string.Join(" · ", parts);
    }

    /// <summary>The line of the summary: "Saúde: 82 % (boa)", or the model when the health is unknown.</summary>
    public static string Summary(HardwareReading battery) =>
        Health(battery) is double health ? $"{L.T("Saúde")}: {health.ToString("0", L.Culture)} % ({L.T(Verdict(health))})" : battery.Name.Trim();
}
