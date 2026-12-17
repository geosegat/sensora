using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Runtime.InteropServices;
using Forms = System.Windows.Forms;

namespace MonitorSensores;

/// <summary>
/// Icon in the Windows notification area that shows the processor temperature as a number on a dark tile,
/// coloured like in the app (gold, amber, red), so it can be read without opening the window.
/// </summary>
public sealed class TrayIcon : IDisposable
{
    private readonly Forms.NotifyIcon _icon;
    private IntPtr _handle;
    private string _drawn = "";

    public event Action? OpenRequested;
    public event Action? ExitRequested;
    public event Action? CheckUpdatesRequested;

    public TrayIcon()
    {
        var menu = new Forms.ContextMenuStrip();
        menu.Items.Add("Abrir o Sensora", null, (_, _) => OpenRequested?.Invoke());
        menu.Items.Add("Procurar atualizações", null, (_, _) => CheckUpdatesRequested?.Invoke());
        menu.Items.Add(new Forms.ToolStripSeparator());
        menu.Items.Add("Sair", null, (_, _) => ExitRequested?.Invoke());

        _icon = new Forms.NotifyIcon { ContextMenuStrip = menu, Text = "Sensora", Visible = true };
        _icon.MouseClick += (_, e) => { if (e.Button == Forms.MouseButtons.Left) OpenRequested?.Invoke(); };
        _icon.BalloonTipClicked += (_, _) => OpenRequested?.Invoke();
        Update(null, HeatLevel.None, "Sensora");
    }

    /// <summary>Redraws the number when it changes and refreshes the tooltip (Windows cuts it at 127 characters).</summary>
    public void Update(double? temperature, HeatLevel level, string tooltip)
    {
        _icon.Text = tooltip.Length > 127 ? tooltip[..127] : tooltip;
        string text = temperature is double t ? Math.Round(t).ToString("0") : "S";
        string key = text + level;
        if (key == _drawn) return;
        _drawn = key;

        Size size = Forms.SystemInformation.SmallIconSize;
        using var bmp = new Bitmap(size.Width, size.Height);
        using (var g = Graphics.FromImage(bmp))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
            g.Clear(Color.Transparent);

            float r = size.Width * 0.2f;
            using (var tile = RoundedRect(new RectangleF(0, 0, size.Width - 0.5f, size.Height - 0.5f), r))
            using (var fill = new SolidBrush(Color.FromArgb(0x1F, 0x21, 0x26)))
                g.FillPath(fill, tile);

            Color color = level switch
            {
                HeatLevel.Warm => Color.FromArgb(0xF2, 0xB3, 0x3D),
                HeatLevel.Hot => Color.FromArgb(0xE5, 0x48, 0x4D),
                HeatLevel.Ok => Color.FromArgb(0xE8, 0xC4, 0x10),
                _ => Color.FromArgb(0xE8, 0xEA, 0xEE),
            };
            // As large as fits on one line inside the tile.
            using var format = new StringFormat(StringFormat.GenericTypographic)
            {
                Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center,
                FormatFlags = StringFormatFlags.NoWrap | StringFormatFlags.NoClip,
            };
            float em = size.Height * 0.8f;
            Font font = new("Segoe UI", em, FontStyle.Bold, GraphicsUnit.Pixel);
            while (em > 6 && g.MeasureString(text, font, int.MaxValue, format).Width > size.Width * 0.94f)
            {
                font.Dispose();
                em -= 0.5f;
                font = new Font("Segoe UI", em, FontStyle.Bold, GraphicsUnit.Pixel);
            }
            using (font)
            using (var brush = new SolidBrush(color))
                g.DrawString(text, font, brush, new RectangleF(0, 0, size.Width, size.Height + 1), format);
        }

        IntPtr old = _handle;
        _handle = bmp.GetHicon();
        _icon.Icon = Icon.FromHandle(_handle);
        if (old != IntPtr.Zero) DestroyIcon(old);
    }

    public void ShowHint(string title, string text) => _icon.ShowBalloonTip(4000, title, text, Forms.ToolTipIcon.None);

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
