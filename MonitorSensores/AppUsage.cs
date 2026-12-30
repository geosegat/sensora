using System.Collections.ObjectModel;
using System.Windows.Media;
using System.Windows.Threading;
using Windows.Networking.Connectivity;

namespace MonitorSensores;

/// <summary>One app in the list: how much (or how fast) it downloaded and uploaded.</summary>
public sealed class AppUsageRow(string name) : Observable
{
    public string Name { get; } = name;

    private ImageSource? _icon;
    public ImageSource? Icon { get => _icon; set => Set(ref _icon, value); }
    private string _download = "", _upload = "";
    public string Download { get => _download; set => Set(ref _download, value); }
    public string Upload { get => _upload; set => Set(ref _upload, value); }
    private double _share;
    /// <summary>Size next to the biggest app in the list, 0 to 1.</summary>
    public double Share { get => _share; set => Set(ref _share, value); }
}

/// <summary>
/// "Consumo de internet" on the network page: the total of the PC and, when opened, each app. The totals come from the history Windows already keeps; "Agora" is
/// measured by TrafficMeter, only while it is on screen. Nothing here is saved, sent, or put in the PC report.
/// </summary>
public sealed class AppUsage : Observable, IDisposable
{
    private const int ShortList = 10;
    private const string Now = "now";

    private readonly record struct Usage(string Name, ImageSource? Icon, double Down, double Up);

    private readonly DispatcherTimer _timer = new();
    private TrafficMeter? _meter;
    private IReadOnlyList<Usage> _apps = [];
    private bool _visible, _busy, _again;

    public AppUsage()
    {
        _period = Periods[1];
        _timer.Tick += async (_, _) => await RefreshAsync();
    }

    public IReadOnlyList<Choice> Periods { get; } =
        [new(Now, L.T("Agora")), new("1", L.T("Hoje")), new("7", L.T("Últimos 7 dias")), new("30", L.T("Últimos 30 dias"))];

    private Choice _period;
    public Choice Period
    {
        get => _period;
        set
        {
            if (value is null || !Set(ref _period, value)) return;
            _apps = [];
            Show();
            Sync();
        }
    }

    public ObservableCollection<AppUsageRow> Rows { get; } = [];
    public bool HasRows => IsOpen && Rows.Count > 0;

    private string _download = "—", _upload = "—";
    /// <summary>Everything the PC moved in the period: the sum of all apps, also the ones not listed.</summary>
    public string Download { get => _download; private set => Set(ref _download, value); }
    public string Upload { get => _upload; private set => Set(ref _upload, value); }

    private bool _open;
    /// <summary>Whether the list by app is open under the total.</summary>
    public bool IsOpen { get => _open; private set => Set(ref _open, value); }
    public bool HasApps => _apps.Count > 0;
    public string OpenText => L.T(IsOpen ? "Esconder os apps" : "Ver por app");

    public void ToggleOpen()
    {
        IsOpen = !IsOpen;
        _all = false;
        Show();
    }

    private string _status = "";
    public string Status { get => _status; private set { if (Set(ref _status, value)) Notify(nameof(HasStatus)); } }
    public bool HasStatus => Status.Length > 0;

    private bool _all;
    public bool HasMore => IsOpen && _apps.Count > ShortList;
    public string MoreText => _all ? L.T("Mostrar menos") : L.English ? $"Show all {_apps.Count}" : $"Mostrar todos os {_apps.Count}";

    public void ToggleAll()
    {
        _all = !_all;
        Show();
    }

    /// <summary>Called when the list appears or disappears: nothing is measured or read while nobody is looking.</summary>
    public void SetVisible(bool visible)
    {
        if (_visible == visible) return;
        _visible = visible;
        Sync();
    }

    private void Sync()
    {
        bool live = _visible && Period.Value == Now;
        if (live) _meter ??= new TrafficMeter();
        else
        {
            _meter?.Dispose();
            _meter = null;
        }
        _timer.Interval = TimeSpan.FromSeconds(live ? 1 : 60);
        _timer.IsEnabled = _visible;
        if (_visible) _ = RefreshAsync();
    }

    private async Task RefreshAsync()
    {
        if (_busy)
        {
            _again = true;
            return;
        }
        _busy = true;
        try
        {
            do
            {
                _again = false;
                Choice period = Period;
                TrafficMeter? meter = _meter;
                string status = "";
                IReadOnlyList<Usage> apps = [];
                if (_apps.Count == 0) Status = L.T(period.Value == Now ? "Medindo…" : "Lendo o histórico do Windows…");
                try
                {
                    if (period.Value != Now) apps = await Task.Run(() => HistoryAsync(int.Parse(period.Value)));
                    else if (meter is { IsRunning: true }) apps = await Task.Run(() => Group(meter.Read().Select(a => (a.Key, a.Value.Down, a.Value.Up))));
                    else status = L.T("Para ver a velocidade de agora, abra o Sensora como administrador.");
                    if (apps.Count == 0 && status.Length == 0)
                        status = L.T(period.Value == Now ? "Nenhum app usando a internet agora." : "O Windows não registrou consumo neste período.");
                }
                catch
                {
                    status = L.T("O Windows não liberou o histórico de consumo neste PC.");
                }
                if (!_visible || period != Period) continue;   // changed while reading
                _apps = apps;
                Status = status;
                Show();
            }
            while (_again && _visible);
        }
        finally { _busy = false; }
    }

    /// <summary>The usage by app that Windows keeps, added up over every network this PC has used.</summary>
    private static async Task<IReadOnlyList<Usage>> HistoryAsync(int days)
    {
        DateTimeOffset end = DateTimeOffset.Now, start = days == 1 ? DateTime.Today : end.AddDays(-days);
        var all = new List<(string, double, double)>();
        foreach (ConnectionProfile network in NetworkInformation.GetConnectionProfiles())
            foreach (AttributedNetworkUsage app in await network.GetAttributedNetworkUsageAsync(start, end, new NetworkUsageStates()))
                all.Add((app.AttributionId ?? "", app.BytesReceived, app.BytesSent));
        return Group(all);
    }

    private static IReadOnlyList<Usage> Group(IEnumerable<(string Id, double Down, double Up)> usage)
    {
        var list = usage.ToList();
        var apps = AppIdentity.Resolve(list.Select(u => u.Id));
        return list.GroupBy(u => apps[u.Id].Name, StringComparer.OrdinalIgnoreCase)
            .Select(g => new Usage(apps[g.First().Id].Name, g.Select(u => apps[u.Id].Icon).FirstOrDefault(i => i is not null),
                g.Sum(u => u.Down), g.Sum(u => u.Up)))
            .OrderByDescending(u => u.Down + u.Up)
            .ToList();
    }

    /// <summary>Updates the lines in place, so the list doesn't flicker.</summary>
    private void Show()
    {
        var shown = _apps.Take(_all ? int.MaxValue : ShortList).ToList();
        double biggest = shown.Count > 0 ? Math.Max(1, shown[0].Down + shown[0].Up) : 1;
        for (int i = 0; i < shown.Count; i++)
        {
            Usage app = shown[i];
            int at = i;
            while (at < Rows.Count && Rows[at].Name != app.Name) at++;
            if (at == Rows.Count) Rows.Insert(i, new AppUsageRow(app.Name));
            else if (at != i) Rows.Move(at, i);

            AppUsageRow row = Rows[i];
            row.Icon = app.Icon;
            row.Download = Text(app.Down);
            row.Upload = Text(app.Up);
            row.Share = (app.Down + app.Up) / biggest;
        }
        while (Rows.Count > shown.Count) Rows.RemoveAt(Rows.Count - 1);
        Download = Text(_apps.Sum(a => a.Down));
        Upload = Text(_apps.Sum(a => a.Up));
        Notify(nameof(HasRows));
        Notify(nameof(HasApps));
        Notify(nameof(OpenText));
        Notify(nameof(HasMore));
        Notify(nameof(MoreText));
    }

    private string Text(double bytes)
    {
        string perSecond = Period.Value == Now ? "/s" : "";
        if (bytes < 1024) return bytes < 1 ? "—" : "< 1 KB" + perSecond;
        string[] units = ["KB", "MB", "GB", "TB"];
        int unit = -1;
        do { bytes /= 1024; unit++; } while (bytes >= 1000 && unit < units.Length - 1);
        return bytes.ToString(unit == 0 || bytes >= 100 ? "0" : "0.0", L.Culture) + " " + units[unit] + perSecond;
    }

    public void Dispose() => SetVisible(false);
}
