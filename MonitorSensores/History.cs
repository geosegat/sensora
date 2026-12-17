using System.Globalization;
using System.Windows;
using System.Windows.Media;

namespace MonitorSensores;

/// <summary>
/// The last 12 hours of the main readings, one point every 5 seconds, kept while the Sensora is open
/// (also when it only sits in the tray). Each point keeps the highest value read in its 5 seconds,
/// so short peaks are not lost.
/// </summary>
public sealed class HistoryStore
{
    public const int StepSeconds = 5;
    private const int MaxPoints = 12 * 3600 / StepSeconds;

    /// <summary>The series, in the order the chart and legend show them.</summary>
    public static readonly (string Key, string Label, bool IsTemperature, Color Color)[] Series =
    [
        ("cpu-temp", "Processador", true, Color.FromRgb(0x4F, 0xC3, 0xF7)),
        ("gpu-temp", "Placa de vídeo", true, Color.FromRgb(0xE5, 0x7C, 0xF5)),
        ("disk-temp", "Disco mais quente", true, Color.FromRgb(0xC8, 0xC8, 0xC8)),
        ("cpu-load", "Processador", false, Color.FromRgb(0x4F, 0xC3, 0xF7)),
        ("gpu-load", "Placa de vídeo", false, Color.FromRgb(0xE5, 0x7C, 0xF5)),
        ("ram-load", "Memória", false, Color.FromRgb(0xC8, 0xC8, 0xC8)),
    ];

    public sealed class Point(DateTime time)
    {
        public DateTime Time { get; } = time;
        public Dictionary<string, double> Values { get; } = [];
    }

    private readonly List<Point> _points = [];
    public IReadOnlyList<Point> Points => _points;

    public event Action? Changed;

    public void Add(IReadOnlyDictionary<string, double> values, DateTime now)
    {
        var bucket = new DateTime(now.Ticks - now.Ticks % TimeSpan.FromSeconds(StepSeconds).Ticks, now.Kind);
        Point point;
        if (_points.Count > 0 && _points[^1].Time == bucket) point = _points[^1];
        else
        {
            point = new Point(bucket);
            _points.Add(point);
            if (_points.Count > MaxPoints) _points.RemoveRange(0, _points.Count - MaxPoints);
        }
        foreach (var (key, _, _, _) in Series)
            if (values.TryGetValue(key, out double v))
                point.Values[key] = point.Values.TryGetValue(key, out double old) ? Math.Max(old, v) : v;
        Changed?.Invoke();
    }
}

/// <summary>The "Histórico" page: a chart of the last minutes or hours, with min, average and max.</summary>
public sealed class HistoryPage : Page
{
    public HistoryStore Store { get; }

    public HistoryPage(HistoryStore store) : base("Histórico", "sensor")
    {
        Store = store;
        _range = Ranges[1];
        _kind = Kinds[0];
        store.Changed += Recount;
    }

    public IReadOnlyList<Choice> Ranges { get; } =
    [
        new("10", L.T("Últimos 10 minutos")), new("30", L.T("Últimos 30 minutos")), new("60", L.T("Última hora")),
        new("180", L.T("Últimas 3 horas")), new("720", L.T("Últimas 12 horas")),
    ];

    public IReadOnlyList<Choice> Kinds { get; } = [new("temp", L.T("Temperaturas")), new("load", L.T("Uso"))];

    private Choice _range;
    public Choice Range { get => _range; set { if (Set(ref _range, value)) Recount(); } }

    private Choice _kind;
    public Choice Kind { get => _kind; set { if (Set(ref _kind, value)) Recount(); } }

    public bool ShowsTemperatures => Kind.Value == "temp";
    public TimeSpan Span => TimeSpan.FromMinutes(int.Parse(Range.Value, CultureInfo.InvariantCulture));

    /// <summary>The series of the chosen kind that have at least one reading.</summary>
    public IEnumerable<(string Key, string Label, bool IsTemperature, Color Color)> Visible =>
        HistoryStore.Series.Where(s => s.IsTemperature == ShowsTemperatures && Store.Points.Any(p => p.Values.ContainsKey(s.Key)));

    public sealed record LegendLine(Brush Brush, string Label, string Text);

    private IReadOnlyList<LegendLine> _legend = [];
    public IReadOnlyList<LegendLine> Legend { get => _legend; private set => Set(ref _legend, value); }

    private string _empty = "";
    public string EmptyText { get => _empty; private set => Set(ref _empty, value); }

    /// <summary>Bumped on every change, so the chart knows to redraw.</summary>
    private int _version;
    public int Version { get => _version; private set => Set(ref _version, value); }

    /// <summary>Recomputes the legend; called on each new point and when the range or kind changes.</summary>
    public void Recount()
    {
        DateTime from = DateTime.Now - Span;
        var shown = Store.Points.Where(p => p.Time >= from).ToList();
        var legend = new List<LegendLine>();
        foreach (var (key, label, isTemp, color) in Visible)
        {
            var values = shown.Where(p => p.Values.ContainsKey(key)).Select(p => p.Values[key]).ToList();
            if (values.Count == 0) continue;
            string F(double v) => isTemp ? L.Temp(v) : $"{v.ToString("0", L.Culture)} %";
            string text = L.English
                ? $"min {F(values.Min())} · avg {F(values.Average())} · max {F(values.Max())}"
                : $"mín {F(values.Min())} · média {F(values.Average())} · máx {F(values.Max())}";
            var brush = new SolidColorBrush(color);
            brush.Freeze();
            legend.Add(new LegendLine(brush, L.T(label), text));
        }
        Legend = legend;
        EmptyText = legend.Count == 0
            ? L.T(ShowsTemperatures ? "Ainda sem temperaturas. Abra o Sensora como administrador pra ler os sensores." : "Ainda sem leituras.")
            : "";
        Version++;
    }
}

/// <summary>Draws a HistoryPage: one line per series over the chosen range, on Speccy's black and green grid.</summary>
public sealed class HistoryChart : FrameworkElement
{
    public static readonly DependencyProperty PageProperty = DependencyProperty.Register(
        nameof(Page), typeof(HistoryPage), typeof(HistoryChart), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty VersionProperty = DependencyProperty.Register(
        nameof(Version), typeof(int), typeof(HistoryChart), new FrameworkPropertyMetadata(0, FrameworkPropertyMetadataOptions.AffectsRender));

    public HistoryPage? Page { get => (HistoryPage?)GetValue(PageProperty); set => SetValue(PageProperty, value); }
    public int Version { get => (int)GetValue(VersionProperty); set => SetValue(VersionProperty, value); }

    private static readonly Brush Back = Freeze(new SolidColorBrush(Colors.Black));
    private static readonly Pen Frame = Freeze(new Pen(new SolidColorBrush(Color.FromRgb(0x9A, 0x9A, 0x9A)), 1));
    private static readonly Pen Grid = Freeze(new Pen(new SolidColorBrush(Color.FromRgb(0x0B, 0x4E, 0x38)), 1));
    private static readonly Brush Label = Freeze(new SolidColorBrush(Color.FromRgb(0x6F, 0xB8, 0x6F)));
    private static readonly Pen Warm = Freeze(new Pen(new SolidColorBrush(Color.FromArgb(0x90, 0xFF, 0xA3, 0x1A)), 1) { DashStyle = DashStyles.Dash });
    private static readonly Pen Hot = Freeze(new Pen(new SolidColorBrush(Color.FromArgb(0x90, 0xEF, 0x44, 0x44)), 1) { DashStyle = DashStyles.Dash });

    private static T Freeze<T>(T f) where T : Freezable { f.Freeze(); return f; }

    protected override void OnRender(DrawingContext dc)
    {
        double w = ActualWidth, h = ActualHeight;
        if (w < 80 || h < 60) return;
        const double left = 44, right = 8, top = 8, bottom = 22;
        var plot = new Rect(left, top, w - left - right, h - top - bottom);
        double dpi = VisualTreeHelper.GetDpi(this).PixelsPerDip;
        var face = new Typeface("Segoe UI");

        dc.DrawRectangle(Back, null, new Rect(0, 0, w, h));
        HistoryPage? page = Page;
        bool temps = page?.ShowsTemperatures ?? true;

        // 0..100 (°C or %), labelled every 25.
        for (int v = 0; v <= 100; v += 25)
        {
            double y = Snap(plot.Bottom - v / 100.0 * plot.Height);
            dc.DrawLine(Grid, new System.Windows.Point(plot.Left, y), new System.Windows.Point(plot.Right, y));
            string text = temps ? L.Temp(v) : $"{v} %";
            var ft = new FormattedText(text, L.Culture, FlowDirection.LeftToRight, face, 10, Label, dpi);
            dc.DrawText(ft, new System.Windows.Point(left - 6 - ft.Width, y - ft.Height / 2));
        }
        if (temps)
        {
            double y50 = Snap(plot.Bottom - 0.5 * plot.Height), y80 = Snap(plot.Bottom - 0.8 * plot.Height);
            dc.DrawLine(Warm, new System.Windows.Point(plot.Left, y50), new System.Windows.Point(plot.Right, y50));
            dc.DrawLine(Hot, new System.Windows.Point(plot.Left, y80), new System.Windows.Point(plot.Right, y80));
        }

        DateTime to = DateTime.Now, from = to - (page?.Span ?? TimeSpan.FromMinutes(30));
        for (int i = 1; i < 6; i++)
        {
            double x = Snap(plot.Left + i / 6.0 * plot.Width);
            dc.DrawLine(Grid, new System.Windows.Point(x, plot.Top), new System.Windows.Point(x, plot.Bottom));
        }
        for (int i = 0; i <= 6; i += 2)
        {
            DateTime t = from + (to - from) * (i / 6.0);
            string text = i == 6 ? L.T("agora") : t.ToString("HH:mm", L.Culture);
            var ft = new FormattedText(text, L.Culture, FlowDirection.LeftToRight, face, 10, Label, dpi);
            double x = plot.Left + i / 6.0 * plot.Width - ft.Width / 2;
            dc.DrawText(ft, new System.Windows.Point(Math.Clamp(x, plot.Left, plot.Right - ft.Width), plot.Bottom + 4));
        }
        dc.DrawRectangle(null, Frame, new Rect(Snap(plot.Left), Snap(plot.Top), Math.Round(plot.Width), Math.Round(plot.Height)));

        if (page is null) return;
        var points = page.Store.Points.Where(p => p.Time >= from).ToList();
        double X(DateTime t) => plot.Left + (t - from).TotalSeconds / (to - from).TotalSeconds * plot.Width;
        double Y(double v) => plot.Bottom - Math.Clamp(v / 100, 0, 1) * plot.Height;

        dc.PushClip(new RectangleGeometry(plot));
        foreach (var (key, _, _, color) in page.Visible)
        {
            var pen = new Pen(new SolidColorBrush(color), 1.6) { LineJoin = PenLineJoin.Round };
            pen.Freeze();
            var geometry = new StreamGeometry();
            using (StreamGeometryContext g = geometry.Open())
            {
                DateTime? last = null;
                foreach (HistoryStore.Point p in points)
                {
                    if (!p.Values.TryGetValue(key, out double v)) { last = null; continue; }
                    var at = new System.Windows.Point(X(p.Time), Y(v));
                    // A gap of more than 3 steps means the app was closed or the PC slept: break the line.
                    bool gap = last is null || (p.Time - last.Value).TotalSeconds > HistoryStore.StepSeconds * 3;
                    if (gap) g.BeginFigure(at, false, false); else g.LineTo(at, true, true);
                    last = p.Time;
                }
            }
            geometry.Freeze();
            dc.DrawGeometry(null, pen, geometry);
            // A lone point (just after opening) would draw nothing: mark the latest reading with a dot.
            if (points.LastOrDefault(p => p.Values.ContainsKey(key)) is { } latest)
                dc.DrawEllipse(pen.Brush, null, new System.Windows.Point(X(latest.Time), Y(latest.Values[key])), 2.5, 2.5);
        }
        dc.Pop();
    }

    private static double Snap(double v) => Math.Round(v) + 0.5;
}
