using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace MonitorSensores;

/// <summary>
/// The picture of a match: name, the main numbers and two charts. The page shows it and "copy" and "save" make a
/// file out of the very same drawing. Always dark, like the widget, whatever the app's theme.
/// </summary>
public sealed class MatchCard : FrameworkElement
{
    private const double W = 800, H = 450, Pad = 28;

    public static readonly DependencyProperty MatchProperty = DependencyProperty.Register(
        nameof(Match), typeof(MatchSummary), typeof(MatchCard), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender,
            (d, e) => AutomationProperties.SetName(d, e.NewValue is MatchSummary m ? InWords(m) : "")));

    public MatchSummary? Match { get => (MatchSummary?)GetValue(MatchProperty); set => SetValue(MatchProperty, value); }

    protected override Size MeasureOverride(Size available)
    {
        double width = Math.Min(double.IsInfinity(available.Width) ? W : available.Width, W * 1.4);
        return new Size(width, width * H / W);
    }

    protected override void OnRender(DrawingContext dc)
    {
        if (Match is not { } match) return;
        dc.PushClip(new RectangleGeometry(new Rect(0, 0, ActualWidth, ActualWidth * H / W), 8, 8));
        dc.PushTransform(new ScaleTransform(ActualWidth / W, ActualWidth / W));
        new Drawing(dc, VisualTreeHelper.GetDpi(this).PixelsPerDip * ActualWidth / W).Draw(match);
        dc.Pop();
        dc.Pop();
    }

    /// <summary>The picture to share, 1600 × 900.</summary>
    public static BitmapSource Picture(MatchSummary match)
    {
        const double scale = 2;
        var visual = new DrawingVisual();
        using (DrawingContext dc = visual.RenderOpen()) new Drawing(dc, scale).Draw(match);
        var picture = new RenderTargetBitmap((int)(W * scale), (int)(H * scale), 96 * scale, 96 * scale, PixelFormats.Pbgra32);
        picture.Render(visual);
        picture.Freeze();
        return picture;
    }

    public static void Save(MatchSummary match, string file)
    {
        var png = new PngBitmapEncoder();
        png.Frames.Add(BitmapFrame.Create(Picture(match)));
        using var stream = File.Create(file);
        png.Save(stream);
    }

    private static string Fps(double? v) => v is double d ? d.ToString("0", L.Culture) : "—";
    private static string Temp(double? v) => v is double d ? L.Temp(d) : "—";

    /// <summary>The same numbers as text, for screen readers.</summary>
    public static string InWords(MatchSummary m) =>
        $"{m.Game}, {L.Duration(m.Seconds)}. {L.T("FPS médio")}: {Fps(m.AverageFps)}. {L.T("FPS nas piores quedas")}: {Fps(m.LowFps)}. " +
        $"{L.T("Máxima do processador")}: {Temp(m.CpuMax)}. {L.T("Máxima da placa de vídeo")}: {Temp(m.GpuMax)}. {m.LimitText}.";

    private sealed class Drawing(DrawingContext dc, double pixelsPerDip)
    {
        private static readonly Brush Back = Solid(0x14, 0x17, 0x1D), Tile = Solid(0x1B, 0x1F, 0x27), Text = Solid(0xF2, 0xF3, 0xF5), Muted = Solid(0xA6, 0xAD, 0xB8);
        private static readonly Brush Good = Solid(0x30, 0xC4, 0x6C), Bad = Solid(0xEF, 0x44, 0x44);
        private static readonly Brush FpsLine = Good, CpuLine = Solid(0x39, 0x87, 0xE5), GpuLine = Solid(0xD5, 0x51, 0x81);   // told apart by colour-blind people too
        private static readonly Pen Grid = Line(Solid(0x2B, 0x31, 0x3B), 1);
        private static readonly BitmapImage Logo = new(new Uri("pack://application:,,,/Sensora;component/Assets/Sensora-64.png"));

        private static SolidColorBrush Solid(byte r, byte g, byte b) { var x = new SolidColorBrush(Color.FromRgb(r, g, b)); x.Freeze(); return x; }
        private static Pen Line(Brush b, double width, bool dashed = false)
        {
            var pen = new Pen(b, width) { LineJoin = PenLineJoin.Round, StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
            if (dashed) pen.DashStyle = new DashStyle([4, 4], 0);
            pen.Freeze();
            return pen;
        }

        private FormattedText Format(string text, double size, Brush brush, bool bold = false, double width = double.PositiveInfinity)
        {
            var face = new Typeface(new FontFamily("Segoe UI"), FontStyles.Normal, bold ? FontWeights.SemiBold : FontWeights.Normal, FontStretches.Normal);
            var t = new FormattedText(text, L.Culture, FlowDirection.LeftToRight, face, size, brush, pixelsPerDip) { MaxLineCount = 1, Trimming = TextTrimming.CharacterEllipsis };
            if (!double.IsInfinity(width)) t.MaxTextWidth = width;
            return t;
        }

        private double Write(string text, double x, double y, double size, Brush brush, bool bold = false, double width = double.PositiveInfinity)
        {
            FormattedText t = Format(text, size, brush, bold, width);
            dc.DrawText(t, new Point(x, y));
            return x + t.Width;
        }

        private void WriteRight(string text, double right, double y, double size, Brush brush)
        {
            FormattedText t = Format(text, size, brush);
            dc.DrawText(t, new Point(right - t.Width, y));
        }

        public void Draw(MatchSummary m)
        {
            dc.DrawRectangle(Back, null, new Rect(0, 0, W, H));

            dc.DrawImage(Logo, new Rect(Pad, 25, 36, 36));
            Write(m.Game, 76, 18, 24, Text, bold: true, width: W - Pad - 76);
            string date = m.Start.ToString(L.English ? "MMMM d, h:mm tt" : "d 'de' MMMM, HH:mm", L.Culture);
            Write($"{date} · {(L.English ? $"{L.Duration(m.Seconds)} played" : $"{L.Duration(m.Seconds)} jogando")}", 76, 49, 13, Muted);

            (string Label, string Value)[] tiles =
            [
                ("FPS médio", Fps(m.AverageFps)), ("FPS nas piores quedas", Fps(m.LowFps)),
                ("Máxima do processador", Temp(m.CpuMax)), ("Máxima da placa de vídeo", Temp(m.GpuMax)),
            ];
            // Not every PC tells everything (integrated graphics often have no temperature): only show what there is.
            if (tiles.Any(t => t.Value != "—")) tiles = tiles.Where(t => t.Value != "—").ToArray();
            const double gap = 10;
            double tileWidth = (W - 2 * Pad - (tiles.Length - 1) * gap) / tiles.Length;
            for (int i = 0; i < tiles.Length; i++)
            {
                double x = Pad + i * (tileWidth + gap);
                dc.DrawRoundedRectangle(Tile, null, new Rect(x, 82, tileWidth, 76), 8, 8);
                Write(L.T(tiles[i].Label), x + 14, 91, 12.5, Muted, width: tileWidth - 20);
                Write(tiles[i].Value, x + 14, 108, 30, Text, bold: true);
            }

            // Tick or exclamation mark, so the colour is not the only sign.
            bool any = m.CpuMax is not null || m.GpuMax is not null, over = m.SecondsOver >= 1;
            if (any)
            {
                var mark = Format(over ? "!" : "✓", 11, Back, bold: true);
                dc.DrawEllipse(over ? Bad : Good, null, new Point(Pad + 8, 181), 8, 8);
                dc.DrawText(mark, new Point(Pad + 8 - mark.Width / 2, 181 - mark.Height / 2));
            }
            Write(m.LimitText, any ? Pad + 24 : Pad, 171, 14, Text);

            const double top = 206, height = 196;
            bool hasFps = m.Points.Any(p => p.Fps is not null);
            double half = (W - 2 * Pad - 14) / 2;
            if (hasFps) FpsChart(m, Panel(new Rect(Pad, top, half, height)));
            TempChart(m, Panel(hasFps ? new Rect(Pad + half + 14, top, half, height) : new Rect(Pad, top, W - 2 * Pad, height)));

            Write(m.Pc, Pad, 415, 12, Muted, width: 480);
            WriteRight("Sensora · sensoraspec.netlify.app", W - Pad, 415, 12, Muted);
        }

        private Rect Panel(Rect area)
        {
            dc.DrawRoundedRectangle(Tile, null, area, 8, 8);
            return area;
        }

        private void FpsChart(MatchSummary m, Rect area)
        {
            double max = Math.Max(30, m.Points.Max(p => p.Fps ?? 0));
            double step = new double[] { 10, 15, 20, 30, 40, 50, 60, 100, 150, 200, 300, 500, 1000 }.First(s => s * 4 >= max || s == 1000);
            double end = Math.Ceiling(max / step) * step;
            Write("FPS", area.X + 14, area.Y + 9, 13, Text, bold: true);
            Plot(m, area, 0, end, Enumerable.Range(0, (int)(end / step) + 1).Select(i => (i * step, (i * step).ToString("0", L.Culture))), 0, [(p => p.Fps, FpsLine)]);
        }

        private void TempChart(MatchSummary m, Rect area)
        {
            Write(L.T("Temperatura"), area.X + 14, area.Y + 9, 13, Text, bold: true);
            var series = new List<(Func<MatchPoint, double?>, Brush)>();
            double x = area.Right - 14;
            foreach (var (peak, label, brush, pick) in new (double?, string, Brush, Func<MatchPoint, double?>)[]
                     { (m.GpuMax, "Placa de vídeo", GpuLine, p => p.Gpu), (m.CpuMax, "Processador", CpuLine, p => p.Cpu) })
            {
                if (peak is null) continue;
                FormattedText name = Format(L.T(label), 12, Muted);
                x -= name.Width;
                dc.DrawText(name, new Point(x, area.Y + 10));
                dc.DrawLine(Line(brush, 2.5), new Point(x - 19, area.Y + 19), new Point(x - 7, area.Y + 19));
                x -= 32;
                series.Add((pick, brush));
            }
            series.Reverse();
            Plot(m, area, 20, 100, new double[] { 20, 40, 60, 80, 100 }.Select(t => (t, L.FromCelsius(t).ToString("0", L.Culture) + "°")), m.Limit, series);
        }

        /// <summary>One chart: grid with its labels, the limit as a dashed line, and one line per series.</summary>
        private void Plot(MatchSummary m, Rect area, double min, double max, IEnumerable<(double Value, string Label)> ticks, double limit,
                          IReadOnlyList<(Func<MatchPoint, double?> Pick, Brush Brush)> series)
        {
            var plot = new Rect(area.X + 44, area.Y + 40, area.Width - 44 - 14, area.Height - 40 - 28);
            double Y(double v) => plot.Bottom - Math.Clamp((v - min) / (max - min), 0, 1) * plot.Height;
            double length = Math.Max(1, m.Points.Count > 0 ? m.Points[^1].At : 1);

            foreach (var (value, label) in ticks)
            {
                dc.DrawLine(Grid, new Point(plot.X, Y(value)), new Point(plot.Right, Y(value)));
                FormattedText t = Format(label, 11.5, Muted);
                dc.DrawText(t, new Point(plot.X - 8 - t.Width, Y(value) - t.Height / 2));
            }
            Write("0", plot.X, plot.Bottom + 6, 11.5, Muted);
            WriteRight(L.Duration(length), plot.Right, plot.Bottom + 6, 11.5, Muted);
            if (limit > min && limit < max) dc.DrawLine(Line(Bad, 1.2, dashed: true), new Point(plot.X, Y(limit)), new Point(plot.Right, Y(limit)));

            foreach (var (pick, brush) in series)
            {
                var geometry = new StreamGeometry();
                using (StreamGeometryContext g = geometry.Open())
                {
                    bool open = false;
                    foreach (MatchPoint p in m.Points)
                    {
                        if (pick(p) is not double v) { open = false; continue; }
                        var at = new Point(plot.X + p.At / length * plot.Width, Y(v));
                        if (open) g.LineTo(at, true, true); else g.BeginFigure(at, false, false);
                        open = true;
                    }
                }
                geometry.Freeze();
                dc.DrawGeometry(null, Line(brush, 1.8), geometry);
            }
        }
    }
}
