using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace MonitorSensores;

/// <summary>A value the widget shows: a temperature (°C), a usage (%) or the FPS, with the bar coloured like the tray S.</summary>
public sealed class WidgetRow(string key, string label) : Observable
{
    /// <summary>Width of the bar inside the 184-pixel card.</summary>
    private const double BarMax = 184;

    public string Key { get; } = key;
    public string Label { get; } = L.T(label);

    private string _value = "—";
    public string Value { get => _value; private set => Set(ref _value, value); }

    private double _barWidth;
    public double BarWidth { get => _barWidth; private set => Set(ref _barWidth, value); }

    private Brush _brush = Brushes.Gray;
    public Brush Brush { get => _brush; private set => Set(ref _brush, value); }

    /// <summary>
    /// Temperatures and usages share the scale: green below 50, amber from 50, red from 80. FPS is the other way
    /// round: green from 60, amber from 30, red below; its bar is full at 144.
    /// </summary>
    public void Update(double? reading)
    {
        if (reading is not double v)
        {
            Value = "—";
            BarWidth = 0;
            Brush = Brushes.Gray;
            return;
        }
        bool isFps = Key == "fps";
        string number = v.ToString("0", L.Culture);
        Value = isFps ? number : Key.EndsWith("-temp") ? L.Temp(v) : $"{number} %";
        BarWidth = Math.Round(Math.Clamp(v / (isFps ? 144 : 100), 0, 1) * BarMax);
        var c = !isFps ? TrayIcon.ColorFor(v) : v >= 60 ? TrayIcon.Cool : v >= 30 ? TrayIcon.Warm : TrayIcon.Hot;
        Brush = Frozen(Color.FromRgb(c.R, c.G, c.B));
    }

    private static readonly Dictionary<Color, Brush> Brushes_ = [];
    private static Brush Frozen(Color c)
    {
        if (!Brushes_.TryGetValue(c, out Brush? b))
        {
            b = new SolidColorBrush(c);
            b.Freeze();
            Brushes_[c] = b;
        }
        return b;
    }
}

/// <summary>A line of the game mode look: a part's name, then its temperature and usage (either can be missing).</summary>
public sealed record WidgetLine(string Label, WidgetRow? First, WidgetRow? Second)
{
    /// <summary>Groups the chosen values by part, in the order they were chosen, temperatures and usages each in their column.</summary>
    public static List<WidgetLine> From(IReadOnlyCollection<WidgetRow> rows)
    {
        bool anyTemp = rows.Any(r => r.Key.EndsWith("-temp"));
        return rows.GroupBy(r => r.Key.Split('-')[0]).Select(part =>
        {
            WidgetRow? temp = part.FirstOrDefault(r => r.Key.EndsWith("-temp"));
            WidgetRow? other = part.FirstOrDefault(r => !r.Key.EndsWith("-temp"));
            string label = part.Key == "disk" ? (L.English ? "DISK" : "DISCO") : part.Key.ToUpperInvariant();
            // FPS stands alone, so it goes in the first column that has numbers.
            return part.Key == "fps" && anyTemp ? new WidgetLine(label, other, null) : new WidgetLine(label, temp, other);
        }).ToList();
    }
}

public partial class WidgetWindow : Window
{
    private readonly ObservableCollection<WidgetRow> _rows = [];
    private int _logoLevel = -1;

    public event Action? OpenRequested;
    public event Action? ClosedByUser;
    public event Action? OnTopChanged;

    public WidgetWindow()
    {
        InitializeComponent();
        _cardShadow = Card.Effect;
        SourceInitialized += (_, _) => SetClickThrough(Settings.Current.WidgetGameMode);
        Rows.ItemsSource = _rows;
        OpenItem.Header = L.T("Abrir o Sensora");
        OnTopItem.Header = L.T("Sempre por cima das janelas");
        GameItem.Header = L.T("Modo jogo (transparente, o mouse passa através)");
        CloseItem.Header = L.T("Fechar o widget");
        EmptyText.Text = L.T("Escolha o que mostrar em Opções.");
        ApplySettings();
        SetLogo(null);

        Loaded += (_, _) => PlaceOnScreen();
        LocationChanged += (_, _) =>
        {
            if (!IsLoaded) return;
            Settings.Current.WidgetLeft = Left;
            Settings.Current.WidgetTop = Top;
        };
        Closed += (_, _) => Settings.Save();
    }

    /// <summary>Picks up the item list, background, game mode and "always on top" after a change in the menus.</summary>
    public void ApplySettings()
    {
        var s = Settings.Current;
        Topmost = s.WidgetOnTop || s.WidgetGameMode;
        OnTopItem.IsChecked = s.WidgetOnTop;
        GameItem.IsChecked = s.WidgetGameMode;

        // The card fades with the chosen background; once it is see-through the text gets a dark outline,
        // so it stays readable over any game or a white window, like Discord's overlay.
        bool solid = s.WidgetBackground >= 60;
        PaintCard(Card.IsMouseOver);
        Card.Effect = solid ? _cardShadow : null;
        Body.Effect = solid ? null : TextOutline;
        Resources["WidgetOutline"] = solid ? null : Outline;
        Resources["WidgetLabel"] = solid ? LabelOnCard : LabelOnGame;
        Header.Visibility = s.WidgetGameMode ? Visibility.Collapsed : Visibility.Visible;
        SetClickThrough(s.WidgetGameMode);

        var keys = s.WidgetItems;
        foreach (WidgetRow gone in _rows.Where(r => !keys.Contains(r.Key)).ToList()) _rows.Remove(gone);
        for (int i = 0; i < keys.Count; i++)
        {
            if (_rows.Any(r => r.Key == keys[i])) continue;
            string label = WidgetOption.All.FirstOrDefault(a => a.Key == keys[i]).Label ?? keys[i];
            _rows.Insert(Math.Min(i, _rows.Count), new WidgetRow(keys[i], ShortLabel(keys[i], label)));
        }

        bool lines = s.WidgetGameMode && s.WidgetGameLines;
        Lines.ItemsSource = lines ? WidgetLine.From(_rows) : null;
        Lines.Visibility = lines ? Visibility.Visible : Visibility.Collapsed;
        Rows.Visibility = lines ? Visibility.Collapsed : Visibility.Visible;
        Card.Width = lines && _rows.Count > 0 ? double.NaN : 210;
        EmptyText.Visibility = _rows.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    /// <summary>
    /// Outside game mode the whole card can be dragged. Windows sends clicks on fully transparent pixels to the
    /// window behind, so the background never goes below alpha 1 (invisible, but clickable), and under the mouse
    /// the card shows itself, so it is clear where to grab it.
    /// </summary>
    private void PaintCard(bool hover)
    {
        var s = Settings.Current;
        hover &= !s.WidgetGameMode;
        int alpha = (int)Math.Round(s.WidgetBackground / 100.0 * 255);
        if (!s.WidgetGameMode) alpha = Math.Max(alpha, hover ? 0x80 : 1);
        Card.Background = new SolidColorBrush(Color.FromArgb((byte)alpha, 0x14, 0x16, 0x19));
        Card.BorderBrush = hover ? CardBorderHover : s.WidgetBackground >= 60 ? CardBorder : Brushes.Transparent;
    }

    private void Card_MouseEnter(object sender, MouseEventArgs e) => PaintCard(true);
    private void Card_MouseLeave(object sender, MouseEventArgs e) => PaintCard(false);

    private static string ShortLabel(string key, string label) => key switch
    {
        "fps" => "FPS",
        "cpu-temp" => "Processador",
        "gpu-temp" => "Placa de vídeo",
        "disk-temp" => "Disco mais quente",
        "cpu-load" => "Uso do processador",
        "gpu-load" => "Uso da placa de vídeo",
        "ram-load" => "Memória em uso",
        _ => label,
    };

    /// <summary>New readings, by key; missing keys show a dash.</summary>
    public void Update(IReadOnlyDictionary<string, double> values, double? averageTemp)
    {
        foreach (WidgetRow row in _rows)
            row.Update(values.TryGetValue(row.Key, out double v) ? v : null);
        SetLogo(averageTemp);
    }

    private void SetLogo(double? celsius)
    {
        int level = celsius is double c ? (int)Math.Round(c) : -1;
        if (level == _logoLevel) return;
        _logoLevel = level;
        using var bmp = TrayIcon.Draw(64, celsius);
        IntPtr h = bmp.GetHbitmap(System.Drawing.Color.FromArgb(0));
        try
        {
            var source = Imaging.CreateBitmapSourceFromHBitmap(h, IntPtr.Zero, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
            source.Freeze();
            Logo.Source = source;
        }
        finally
        {
            DeleteObject(h);
        }
    }

    /// <summary>Where it was last left, if that is still on a screen; otherwise the bottom-right corner.</summary>
    private void PlaceOnScreen()
    {
        Rect area = SystemParameters.WorkArea;
        double left = Settings.Current.WidgetLeft ?? area.Right - ActualWidth - 12;
        double top = Settings.Current.WidgetTop ?? area.Bottom - ActualHeight - 12;
        bool visible = left + 40 >= SystemParameters.VirtualScreenLeft
                       && left + 40 <= SystemParameters.VirtualScreenLeft + SystemParameters.VirtualScreenWidth
                       && top >= SystemParameters.VirtualScreenTop
                       && top + 20 <= SystemParameters.VirtualScreenTop + SystemParameters.VirtualScreenHeight;
        if (!visible) (left, top) = (area.Right - ActualWidth - 12, area.Bottom - ActualHeight - 12);
        Left = left;
        Top = top;
    }

    private void Card_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ClickCount == 2) { OpenRequested?.Invoke(); return; }
        try { DragMove(); } catch (InvalidOperationException) { }
        Settings.Save();
    }

    private void Open_Click(object sender, RoutedEventArgs e) => OpenRequested?.Invoke();

    private void OnTop_Click(object sender, RoutedEventArgs e)
    {
        Settings.Current.WidgetOnTop = OnTopItem.IsChecked;
        Settings.Save();
        Topmost = OnTopItem.IsChecked;
        OnTopChanged?.Invoke();
    }

    private void Close_Click(object sender, RoutedEventArgs e) => ClosedByUser?.Invoke();

    private static readonly Brush LabelOnCard = FrozenBrush(Color.FromRgb(0xAE, 0xB4, 0xBD));
    private static readonly Brush LabelOnGame = FrozenBrush(Color.FromRgb(0xF2, 0xF3, 0xF5));
    private static readonly Brush Outline = FrozenBrush(Color.FromArgb(0xE6, 0, 0, 0));
    private static readonly Brush CardBorder = FrozenBrush(Color.FromArgb(0x33, 0xFF, 0xFF, 0xFF));
    private static readonly Brush CardBorderHover = FrozenBrush(Color.FromArgb(0x80, 0xFF, 0xFF, 0xFF));
    private static readonly System.Windows.Media.Effects.DropShadowEffect TextOutline = FrozenEffect(
        new() { BlurRadius = 2.5, ShadowDepth = 0, Opacity = 1, Color = Colors.Black, RenderingBias = System.Windows.Media.Effects.RenderingBias.Performance });
    private System.Windows.Media.Effects.Effect? _cardShadow;

    private static Brush FrozenBrush(Color c) { var b = new SolidColorBrush(c); b.Freeze(); return b; }
    private static System.Windows.Media.Effects.DropShadowEffect FrozenEffect(System.Windows.Media.Effects.DropShadowEffect e) { e.Freeze(); return e; }

    private const int GWL_EXSTYLE = -20, WS_EX_TRANSPARENT = 0x20, WS_EX_TOOLWINDOW = 0x80, WS_EX_NOACTIVATE = 0x08000000;

    /// <summary>In game mode the mouse goes through the widget to the game; turn it off in the Sensora's Widget menu or the tray.</summary>
    private void SetClickThrough(bool on)
    {
        IntPtr hwnd = new WindowInteropHelper(this).Handle;
        if (hwnd == IntPtr.Zero) return;   // not shown yet: SourceInitialized calls again
        int style = GetWindowLong(hwnd, GWL_EXSTYLE) | WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE;
        style = on ? style | WS_EX_TRANSPARENT : style & ~WS_EX_TRANSPARENT;
        SetWindowLong(hwnd, GWL_EXSTYLE, style);
    }

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern int GetWindowLong(IntPtr hwnd, int index);

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern int SetWindowLong(IntPtr hwnd, int index, int value);

    public event Action? GameModeChanged;

    private void Game_Click(object sender, RoutedEventArgs e)
    {
        Settings.Current.WidgetGameMode = GameItem.IsChecked;
        if (GameItem.IsChecked && Settings.Current.WidgetBackground >= 60) Settings.Current.WidgetBackground = 0;
        Settings.Save();
        ApplySettings();
        GameModeChanged?.Invoke();
    }

    [System.Runtime.InteropServices.DllImport("gdi32.dll")]
    private static extern bool DeleteObject(IntPtr handle);
}
