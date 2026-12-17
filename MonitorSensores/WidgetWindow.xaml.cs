using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace MonitorSensores;

/// <summary>A value the widget shows: a temperature (°C) or a usage (%), with the bar coloured like the tray S.</summary>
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

    /// <summary>Temperatures and usages share the scale: green below 50, amber from 50, red from 80.</summary>
    public void Update(double? reading, bool isTemperature)
    {
        if (reading is not double v)
        {
            Value = "—";
            BarWidth = 0;
            Brush = Brushes.Gray;
            return;
        }
        Value = isTemperature ? L.Temp(v) : $"{v.ToString("0", L.Culture)} %";
        BarWidth = Math.Round(Math.Clamp(v / 100, 0, 1) * BarMax);
        var c = TrayIcon.ColorFor(v);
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
        Rows.ItemsSource = _rows;
        OpenItem.Header = L.T("Abrir o Sensora");
        OnTopItem.Header = L.T("Sempre por cima das janelas");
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

    /// <summary>Picks up the item list and "always on top" after a change on the Options page.</summary>
    public void ApplySettings()
    {
        Topmost = Settings.Current.WidgetOnTop;
        OnTopItem.IsChecked = Topmost;
        var keys = Settings.Current.WidgetItems;
        foreach (WidgetRow gone in _rows.Where(r => !keys.Contains(r.Key)).ToList()) _rows.Remove(gone);
        for (int i = 0; i < keys.Count; i++)
        {
            if (_rows.Any(r => r.Key == keys[i])) continue;
            string label = WidgetOption.All.FirstOrDefault(a => a.Key == keys[i]).Label ?? keys[i];
            _rows.Insert(Math.Min(i, _rows.Count), new WidgetRow(keys[i], ShortLabel(keys[i], label)));
        }
        EmptyText.Visibility = _rows.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private static string ShortLabel(string key, string label) => key switch
    {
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
            row.Update(values.TryGetValue(row.Key, out double v) ? v : null, row.Key.EndsWith("-temp"));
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

    [System.Runtime.InteropServices.DllImport("gdi32.dll")]
    private static extern bool DeleteObject(IntPtr handle);
}
