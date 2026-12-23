using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using Forms = System.Windows.Forms;

namespace MonitorSensores;

/// <summary>
/// Icon in the Windows notification area: the Sensora S, filled from the bottom like a thermometer up to the
/// average temperature, in green (cool), amber (warm) or red (hot). The exact numbers are in its tooltip.
/// </summary>
public sealed class TrayIcon : IDisposable
{
    private readonly Forms.NotifyIcon _icon;
    private readonly Forms.ToolStripMenuItem _widgetItem;
    private IntPtr _handle;
    private string _drawn = "";

    public event Action? OpenRequested;
    public event Action? ExitRequested;
    public event Action? CheckUpdatesRequested;
    public event Action? WidgetToggleRequested;

    // Same S and colours as the app icon and the opening screen (SplashWindow.xaml), on a 256 grid.
    private static readonly Color Tile = Color.FromArgb(0x17, 0x19, 0x1F);
    private static readonly Color Empty = Color.FromArgb(0x3A, 0x40, 0x4A);
    public static readonly Color Cool = Color.FromArgb(0x30, 0xC4, 0x6C);
    public static readonly Color Warm = Color.FromArgb(0xFF, 0xA3, 0x1A);
    public static readonly Color Hot = Color.FromArgb(0xEF, 0x44, 0x44);

    public TrayIcon()
    {
        var menu = new Forms.ContextMenuStrip();
        menu.Items.Add(L.T("Abrir o Sensora"), null, (_, _) => OpenRequested?.Invoke());
        _widgetItem = new Forms.ToolStripMenuItem(L.T("Widget na tela"), null, (_, _) => WidgetToggleRequested?.Invoke());
        menu.Items.Add(_widgetItem);
        _gameItem = new Forms.ToolStripMenuItem(L.T("Modo jogo do widget"), null, (_, _) => GameModeToggleRequested?.Invoke());
        menu.Items.Add(_gameItem);
        menu.Items.Add(L.T("Procurar atualizações"), null, (_, _) => CheckUpdatesRequested?.Invoke());
        menu.Items.Add(new Forms.ToolStripSeparator());
        menu.Items.Add(L.T("Sair"), null, (_, _) => ExitRequested?.Invoke());

        _icon = new Forms.NotifyIcon { ContextMenuStrip = menu, Text = "Sensora", Visible = true };
        _icon.MouseClick += (_, e) => { if (e.Button == Forms.MouseButtons.Left) OpenRequested?.Invoke(); };
        _icon.BalloonTipClicked += (_, _) => (_onBalloonClick ?? OpenRequested)?.Invoke();
        Update(null, "Sensora");
    }

    public bool WidgetChecked { set => _widgetItem.Checked = value; }
    public bool GameModeChecked { set => _gameItem.Checked = value; }
    public event Action? GameModeToggleRequested;
    private readonly Forms.ToolStripMenuItem _gameItem;

    /// <summary>Green below 50 °C, amber from 50, red from 80.</summary>
    public static Color ColorFor(double celsius) => celsius >= 80 ? Hot : celsius >= 50 ? Warm : Cool;

    /// <summary>Redraws when the level changes and refreshes the tooltip (Windows cuts it at 127 characters).</summary>
    public void Update(double? celsius, string tooltip)
    {
        _icon.Text = tooltip.Length > 127 ? tooltip[..127] : tooltip;

        Size size = Forms.SystemInformation.SmallIconSize;
        // Redraw only when a pixel row or the colour would change.
        int rows = celsius is double c ? (int)Math.Round(Math.Clamp(c / 100, 0, 1) * size.Height) : -1;
        string key = $"{rows}-{(celsius is double t ? ColorFor(t).ToArgb() : 0)}";
        if (key == _drawn) return;
        _drawn = key;

        using var bmp = Draw(size.Width, celsius);
        IntPtr old = _handle;
        _handle = bmp.GetHicon();
        _icon.Icon = Icon.FromHandle(_handle);
        if (old != IntPtr.Zero) DestroyIcon(old);
    }

    /// <summary>The S tile at any size, filled up to the temperature (empty when there is none).</summary>
    public static Bitmap Draw(int px, double? celsius)
    {
        var bmp = new Bitmap(px, px);
        using var g = Graphics.FromImage(bmp);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(Color.Transparent);
        float k = px / 256f;

        using (var tile = RoundedRect(new RectangleF(0, 0, px - 0.5f, px - 0.5f), 44 * k))
        using (var brush = new SolidBrush(Tile))
            g.FillPath(brush, tile);

        using var s = SPath(k);
        // Thicker than the big logo, so the S still reads at 16 pixels.
        float width = Math.Max(32 * k * 1.3f, 2.4f);
        using (var pen = StrokePen(Empty, width)) g.DrawPath(pen, s);

        if (celsius is double c)
        {
            // Like the logo: the S is three bands, green at the bottom, amber in the middle, red on top.
            // It fills from the bottom; each band keeps its own colour, so amber only shows from 50 °C
            // and red only from 80 °C. The S spans rows 34..222 of 256.
            float sTop = 34 * k, sBottom = 222 * k, third = (sBottom - sTop) / 3;
            double level = c < 50 ? c / 50 / 3
                         : c < 80 ? (1 + (c - 50) / 30) / 3
                         : (2 + Math.Min(c - 80, 20) / 20) / 3;
            float top = (float)(sBottom - Math.Clamp(level, 0.1, 1) * (sBottom - sTop));
            (Color color, float from, float to)[] bands =
            [
                (Cool, sBottom - third, px),          // the bottom band also covers the round cap below the S
                (Warm, sTop + third, sBottom - third),
                (Hot, 0, sTop + third),               // and the top band the cap above it
            ];
            foreach (var (color, from, to) in bands)
            {
                float y = Math.Max(from, top);
                if (y >= to) continue;
                g.SetClip(new RectangleF(0, y, px, to - y));
                using var pen = StrokePen(color, width);
                g.DrawPath(pen, s);
                g.ResetClip();
            }
        }
        return bmp;
    }

    private static GraphicsPath SPath(float k)
    {
        PointF P(float x, float y) => new(x * k, y * k);
        var p = new GraphicsPath();
        p.AddBezier(P(82, 172), P(88, 194), P(106, 206), P(128, 206));
        p.AddBezier(P(128, 206), P(156, 206), P(176, 190), P(176, 166));
        p.AddBezier(P(176, 166), P(176, 142), P(152, 134), P(128, 128));
        p.AddBezier(P(128, 128), P(104, 122), P(80, 114), P(80, 90));
        p.AddBezier(P(80, 90), P(80, 66), P(100, 50), P(128, 50));
        p.AddBezier(P(128, 50), P(150, 50), P(168, 62), P(174, 84));
        return p;
    }

    private static Pen StrokePen(Color color, float width) =>
        new(color, width) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round };

    public void ShowHint(string title, string text) => Show(4000, L.T(title), L.T(text), Forms.ToolTipIcon.None);

    /// <summary>A notification whose text is already translated (it carries readings).</summary>
    public void ShowAlert(string title, string text) => Show(8000, title, text, Forms.ToolTipIcon.Warning);

    /// <summary>A game's summary, also already translated; clicking it opens the summary instead of just the window.</summary>
    public void ShowMatch(string title, string text, Action click) => Show(8000, title, text, Forms.ToolTipIcon.None, click);

    private Action? _onBalloonClick;

    private void Show(int time, string title, string text, Forms.ToolTipIcon icon, Action? click = null)
    {
        _onBalloonClick = click;
        _icon.ShowBalloonTip(time, title, text, icon);
    }

    public void Dispose()
    {
        _icon.Visible = false;
        _icon.Dispose();
        if (_handle != IntPtr.Zero) DestroyIcon(_handle);
        _handle = IntPtr.Zero;
    }

    private static GraphicsPath RoundedRect(RectangleF b, float r)
    {
        var p = new GraphicsPath();
        float d = r * 2;
        p.AddArc(b.X, b.Y, d, d, 180, 90);
        p.AddArc(b.Right - d, b.Y, d, d, 270, 90);
        p.AddArc(b.Right - d, b.Bottom - d, d, d, 0, 90);
        p.AddArc(b.X, b.Bottom - d, d, d, 90, 90);
        p.CloseFigure();
        return p;
    }

    [DllImport("user32.dll")]
    private static extern bool DestroyIcon(IntPtr handle);
}
