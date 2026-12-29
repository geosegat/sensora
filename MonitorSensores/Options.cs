using System.Text;

namespace MonitorSensores;

/// <summary>A choice in a list on the Options page (language, theme, refresh interval).</summary>
public sealed record Choice(string Value, string Text)
{
    public override string ToString() => Text;
}

/// <summary>One thing the widget can show, with its check box on the Options page.</summary>
public sealed class WidgetOption(string key, string label, Action changed) : Observable
{
    public string Key { get; } = key;
    public string Label { get; } = L.T(label);

    public bool IsOn
    {
        get => Settings.Current.WidgetItems.Contains(Key);
        set
        {
            if (value == IsOn) return;
            if (value) Settings.Current.WidgetItems.Add(Key); else Settings.Current.WidgetItems.Remove(Key);
            // Keep the order of the list below, whatever order the boxes were ticked in.
            Settings.Current.WidgetItems = All.Select(a => a.Key).Where(Settings.Current.WidgetItems.Contains).ToList();
            Notify(nameof(IsOn));
            changed();
        }
    }

    public static readonly (string Key, string Label)[] All =
    [
        ("fps", "FPS do jogo"),
        ("cpu-temp", "Temperatura do processador"),
        ("gpu-temp", "Temperatura da placa de vídeo"),
        ("disk-temp", "Disco mais quente"),
        ("cpu-load", "Uso do processador"),
        ("gpu-load", "Uso da placa de vídeo"),
        ("ram-load", "Memória em uso"),
    ];
}

/// <summary>The Options page. Every change is saved at once; MainWindow reacts through the callbacks.</summary>
public sealed class OptionsPage : Page
{
    private readonly Action _unitChanged, _refreshChanged, _widgetChanged;
    private readonly Action<string> _languageChanged;

    public OptionsPage(Action unitChanged, Action refreshChanged, Action widgetChanged, Action<string> languageChanged)
        : base("Opções", "options")
    {
        _unitChanged = unitChanged;
        _refreshChanged = refreshChanged;
        _widgetChanged = widgetChanged;
        _languageChanged = languageChanged;
        WidgetItems = WidgetOption.All.Select(a => new WidgetOption(a.Key, a.Label, Changed(widgetChanged))).ToList();
        _startWithWindows = Settings.Current.StartWithWindows;
    }

    private static Action Changed(Action then) => () => { Settings.Save(); then(); };

    // ---- General ----

    public IReadOnlyList<Choice> Languages { get; } = [new("pt", "Português"), new("en", "English")];
    public Choice Language
    {
        get => Languages.First(c => c.Value == Settings.Current.Language);
        set
        {
            if (value is null || value.Value == Settings.Current.Language) return;
            _languageChanged(value.Value);
            Notify(nameof(Language));   // snaps back if the user chose to change later
        }
    }

    public bool Celsius
    {
        get => Settings.Current.Unit == TempUnit.Celsius;
        set { if (value) SetUnit(TempUnit.Celsius); }
    }

    public bool Fahrenheit
    {
        get => Settings.Current.Unit == TempUnit.Fahrenheit;
        set { if (value) SetUnit(TempUnit.Fahrenheit); }
    }

    private void SetUnit(TempUnit unit)
    {
        if (Settings.Current.Unit == unit) return;
        Settings.Current.Unit = unit;
        Settings.Save();
        Notify(nameof(Celsius));
        Notify(nameof(Fahrenheit));
        _unitChanged();
    }

    public IReadOnlyList<Choice> Themes { get; } =
        [new("System", L.T("Igual ao Windows")), new("Light", L.T("Claro")), new("Dark", L.T("Escuro"))];
    public Choice Theme
    {
        get => Themes.FirstOrDefault(c => c.Value == Settings.Current.Theme) ?? Themes[0];
        set
        {
            if (value is null || value.Value == Settings.Current.Theme) return;
            Settings.Current.Theme = value.Value;
            Settings.Save();
            Appearance.ApplyTheme(value.Value);
            Notify(nameof(Theme));
        }
    }

    public IReadOnlyList<Choice> Intervals { get; } =
        [new("1", L.T("A cada 1 segundo")), new("2", L.T("A cada 2 segundos")), new("5", L.T("A cada 5 segundos"))];
    public Choice Interval
    {
        get => Intervals.First(c => c.Value == Settings.Current.RefreshSeconds.ToString());
        set
        {
            if (value is null || value.Value == Settings.Current.RefreshSeconds.ToString()) return;
            Settings.Current.RefreshSeconds = int.Parse(value.Value);
            Settings.Save();
            Notify(nameof(Interval));
            _refreshChanged();
        }
    }

    private bool _startWithWindows;
    public bool StartWithWindows
    {
        get => _startWithWindows;
        set
        {
            if (value == _startWithWindows) return;
            string? error = Autostart.Set(value);
            if (error is null)
            {
                _startWithWindows = value;
                Settings.Current.StartWithWindows = value;
                Settings.Save();
                AutostartNote = "";
            }
            else
            {
                AutostartNote = L.T("O Windows não deixou mudar isso: ") + error;
            }
            Notify(nameof(StartWithWindows));
        }
    }

    private string _autostartNote = "";
    public string AutostartNote { get => _autostartNote; set { Set(ref _autostartNote, value); Notify(nameof(HasAutostartNote)); } }
    public bool HasAutostartNote => _autostartNote.Length > 0;

    /// <summary>
    /// Starting with Windows comes on by default: turned on once per PC, also for who had the app before it was so.
    /// If Windows refuses, the next start tries again. True when this call turned it on.
    /// </summary>
    public async Task<bool> TurnOnAutostartOnceAsync()
    {
        if (Settings.Current.AutostartDefaulted) return false;
        bool wasOn = await Task.Run(Autostart.IsOn);   // runs schtasks.exe, so keep it off the UI thread
        if (!wasOn && await Task.Run(() => Autostart.Set(true)) is not null) return false;
        Settings.Current.AutostartDefaulted = true;
        Settings.Save();
        return !wasOn;
    }

    /// <summary>Brings the box in line with Windows, in case the task was removed outside the app.</summary>
    public async Task SyncAutostartAsync()
    {
        bool on = await Task.Run(Autostart.IsOn);
        if (on == _startWithWindows) return;
        _startWithWindows = on;
        Settings.Current.StartWithWindows = on;
        Settings.Save();
        Notify(nameof(StartWithWindows));
    }

    // ---- Widget ----

    public bool WidgetOn
    {
        get => Settings.Current.WidgetOn;
        set
        {
            if (value == Settings.Current.WidgetOn) return;
            Settings.Current.WidgetOn = value;
            Settings.Save();
            Notify(nameof(WidgetOn));
            _widgetChanged();
        }
    }

    public bool WidgetOnTop
    {
        get => Settings.Current.WidgetOnTop;
        set
        {
            if (value == Settings.Current.WidgetOnTop) return;
            Settings.Current.WidgetOnTop = value;
            Settings.Save();
            Notify(nameof(WidgetOnTop));
            _widgetChanged();
        }
    }

    /// <summary>For when the widget is closed or pinned from its own menu.</summary>
    public void Refresh()
    {
        Notify(nameof(WidgetOn));
        Notify(nameof(WidgetOnTop));
    }

    public IReadOnlyList<WidgetOption> WidgetItems { get; }

    // ---- Report ----

    private string _reportNote = "";
    public string ReportNote { get => _reportNote; set => Set(ref _reportNote, value); }
}

/// <summary>Everything the app shows, as plain text, to save or paste in a forum or chat.</summary>
public static class Report
{
    public static string Build(IEnumerable<Page> pages, string version)
    {
        var sb = new StringBuilder();
        sb.AppendLine(L.English
            ? $"Sensora {version} · report from {DateTime.Now.ToString("g", L.Culture)}"
            : $"Sensora {version} · relatório de {DateTime.Now.ToString("g", L.Culture)}");
        sb.AppendLine(new string('=', 60));

        foreach (Page page in pages)
        {
            switch (page)
            {
                case SummaryPage summary:
                    Title(sb, summary.Title);
                    sb.AppendLine($"  {L.T("Sistema operacional")}: {summary.OsName}");
                    if (summary.Uptime.Length > 0) sb.AppendLine($"  {summary.Uptime}");
                    foreach (SummarySection section in summary.Sections)
                    {
                        sb.AppendLine($"  {section.Category}");
                        foreach (SummaryLine line in section.Lines)
                            sb.AppendLine($"    {line.Text}{(line.HasBar ? $"  ({line.Display})" : "")}");
                    }
                    break;

                case CategoryPage category when category.HasInfo || category.Cards.Count > 0:
                    Title(sb, category.Title);
                    foreach (InfoGroup group in category.Groups)
                    {
                        if (group.HasTitle) sb.AppendLine($"  [{group.Title}]");
                        foreach (InfoLine line in group.Lines)
                            sb.AppendLine($"    {line.Label}: {line.Value}");
                    }
                    foreach (HardwareCard card in category.Cards)
                    {
                        sb.AppendLine($"  [{L.T("Sensores")} · {card.Title}]");
                        foreach (SensorRow row in card.Rows)
                            sb.AppendLine($"    {row.Name}: {row.Display}");
                    }
                    break;
            }
        }
        return sb.ToString();
    }

    private static void Title(StringBuilder sb, string title)
    {
        sb.AppendLine();
        sb.AppendLine(title.ToUpper(L.Culture));
        sb.AppendLine(new string('-', title.Length));
    }
}
