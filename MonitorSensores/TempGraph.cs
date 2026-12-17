using System.ComponentModel;
using System.Globalization;
using System.Windows;
using System.Windows.Media;

namespace MonitorSensores;

/// <summary>
/// The panel that opens under a temperature when its meter is clicked, drawn like Speccy's: on the left a tall
/// meter of lit cells with the current value under it, on the right a black chart with a green grid where the
/// temperature line scrolls in from the right, one step per reading, on a 0–100 °C scale.
/// </summary>
public sealed class TempGraph : FrameworkElement
{
    public static readonly DependencyProperty SourceProperty = DependencyProperty.Register(
        nameof(Source), typeof(Gauge), typeof(TempGraph),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender, OnSourceChanged));

    public Gauge? Source
    {
        get => (Gauge?)GetValue(SourceProperty);
        set => SetValue(SourceProperty, value);
    }

    private const double MeterWidth = 58, Gap = 4, Cell = 12, Step = 3;

    private static readonly Brush Black = Freeze(new SolidColorBrush(Color.FromRgb(0x00, 0x00, 0x00)));
    private static readonly Pen Frame = Freeze(new Pen(new SolidColorBrush(Color.FromRgb(0x9A, 0x9A, 0x9A)), 1));
    private static readonly Pen Grid = Freeze(new Pen(new SolidColorBrush(Color.FromRgb(0x0B, 0x6E, 0x4F)), 1));
    private static readonly Brush Unlit = Freeze(new SolidColorBrush(Color.FromRgb(0x00, 0x44, 0x00)));
    private static readonly Brush Muted = Freeze(new SolidColorBrush(Color.FromRgb(0x6F, 0xB8, 0x6F)));

    private static T Freeze<T>(T f) where T : Freezable { f.Freeze(); return f; }

    public TempGraph()
    {
        Height = 170;
        SnapsToDevicePixels = true;
        UseLayoutRounding = true;
        RenderOptions.SetEdgeMode(this, EdgeMode.Aliased);
    }

    private static void OnSourceChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        var graph = (TempGraph)d;
        if (e.OldValue is Gauge old) old.PropertyChanged -= graph.OnGaugeChanged;
        if (e.NewValue is Gauge now) now.PropertyChanged += graph.OnGaugeChanged;
    }

    private void OnGaugeChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(Gauge.Revision) && IsVisible) InvalidateVisual();
    }

    protected override Size MeasureOverride(Size available) =>
        new(double.IsInfinity(available.Width) ? 600 : available.Width, Height);

    protected override void OnRender(DrawingContext dc)
    {
        double w = Math.Floor(ActualWidth), h = Math.Floor(ActualHeight);
        if (w < MeterWidth + 60 || Source is not { } gauge) return;
        double[] values = gauge.History.ToArray();
        double current = values.Length > 0 ? values[^1] : 0;
        Brush lit = LevelBrush(gauge.Level);

        // ---- Tall meter on the left ----
        var meter = new Rect(0, 0, MeterWidth, h);
        dc.DrawRectangle(Black, null, meter);
        dc.DrawRectangle(null, Frame, Half(meter));

        var label = Text(L.Temp(current), 11, lit);
        double barsBottom = h - label.Height - 8, barsTop = 8;
        int rows = (int)((barsBottom - barsTop) / 3);
        int litRows = (int)Math.Round(rows * Math.Clamp(current / 100, 0, 1));
        double colW = 13, left = Math.Floor((MeterWidth - colW * 2 - 2) / 2);
        for (int i = 0; i < rows; i++)
        {
            double y = barsBottom - (i + 1) * 3;
            Brush b = i < litRows ? lit : Unlit;
            dc.DrawRectangle(b, null, new Rect(left, y, colW, 2));
            dc.DrawRectangle(b, null, new Rect(left + colW + 2, y, colW, 2));
        }
        dc.DrawText(label, new Point(Math.Round((MeterWidth - label.Width) / 2), h - label.Height - 4));

        // ---- Chart on the right ----
        double x0 = MeterWidth + Gap;
        var chart = new Rect(x0, 0, w - x0, h);
        dc.DrawRectangle(Black, null, chart);
        for (double x = chart.Right - Cell; x > chart.Left; x -= Cell)
            dc.DrawLine(Grid, new Point(Math.Floor(x) + 0.5, 1), new Point(Math.Floor(x) + 0.5, h - 1));
        for (double y = Cell; y < h; y += Cell)
            dc.DrawLine(Grid, new Point(x0 + 1, y + 0.5), new Point(chart.Right - 1, y + 0.5));
        dc.DrawRectangle(null, Frame, Half(chart));

        if (values.Length > 0)
        {
            double Y(double v) => Math.Round(h - 2 - Math.Clamp(v, 0, 100) / 100 * (h - 4)) + 0.5;
            var line = new StreamGeometry();
            using (var g = line.Open())
            {
                int visible = Math.Min(values.Length, (int)((chart.Width - 2) / Step) + 1);
                double x = chart.Right - 2;
                g.BeginFigure(new Point(x, Y(values[^1])), false, false);
                for (int i = 1; i < visible; i++)
                {
                    x -= Step;
                    g.LineTo(new Point(x, Y(values[^(i + 1)])), true, false);
                }
                if (visible == 1) g.LineTo(new Point(x - Step, Y(values[^1])), true, false);
            }
            line.Freeze();
            using (new ClipScope(dc, chart))
                dc.DrawGeometry(null, new Pen(lit, 1.5), line);

            double min = values.Min(), max = values.Max(), avg = values.Average();
            string stats0 = L.English
                ? $"min {L.Temp(min)}   ·   avg {L.Temp(avg)}   ·   max {L.Temp(max)}   ·   last {Duration(values.Length * Settings.Current.RefreshSeconds)}"
                : $"mín {L.Temp(min)}   ·   média {L.Temp(avg)}   ·   máx {L.Temp(max)}   ·   últimos {Duration(values.Length * Settings.Current.RefreshSeconds)}";
            var stats = Text(stats0, 11, Muted);
            dc.DrawRectangle(Black, null, new Rect(x0 + 6, 5, stats.Width + 8, stats.Height + 2));
            dc.DrawText(stats, new Point(x0 + 10, 6));
        }
    }

    private static string Duration(int seconds) => seconds < 60 ? $"{seconds} s" : $"{seconds / 60} min";

    private static Rect Half(Rect r) => new(r.X + 0.5, r.Y + 0.5, r.Width - 1, r.Height - 1);

    private static Brush LevelBrush(HeatLevel level) => level switch
    {
        HeatLevel.Warm => Freeze(new SolidColorBrush(Color.FromRgb(0xF2, 0xB3, 0x3D))),
        HeatLevel.Hot => Freeze(new SolidColorBrush(Color.FromRgb(0xE5, 0x48, 0x4D))),
        _ => Freeze(new SolidColorBrush(Color.FromRgb(0x00, 0xFF, 0x00))),
    };

    private FormattedText Text(string s, double size, Brush brush) =>
        new(s, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight, new Typeface("Segoe UI"), size, brush,
            VisualTreeHelper.GetDpi(this).PixelsPerDip);

    private readonly struct ClipScope : IDisposable
    {
        private readonly DrawingContext _dc;
        public ClipScope(DrawingContext dc, Rect clip) { _dc = dc; dc.PushClip(new RectangleGeometry(clip)); }
        public void Dispose() => _dc.Pop();
    }
}
