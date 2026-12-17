using System.Collections.ObjectModel;
using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Data;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using LibreHardwareMonitor.Hardware;

namespace MonitorSensores;

public partial class MainWindow : Window
{
    private readonly ObservableCollection<Page> _pages = [];
    private readonly Dictionary<string, CategoryPage> _categories = [];
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromSeconds(1) };
    private SummaryPage? _summary;
    private SystemInfo? _info;
    private SensorService? _service;
    private bool _busy;

    private TrayIcon? _tray;
    private bool _exiting;      // true once the app is really closing, not just going to the tray
    private bool _hintShown;

    private readonly Updater _updater = new();
    private readonly DispatcherTimer _updateTimer = new() { Interval = TimeSpan.FromHours(4) };

    public MainWindow()
    {
        InitializeComponent();
        Nav.ItemsSource = _pages;
        UpdatePanel.DataContext = _updater;

        bool admin = new System.Security.Principal.WindowsPrincipal(System.Security.Principal.WindowsIdentity.GetCurrent())
            .IsInRole(System.Security.Principal.WindowsBuiltInRole.Administrator);
        if (!admin)
        {
            ShowWarning("O Sensora está aberto sem permissão de administrador, então algumas temperaturas não aparecem. " +
                        "Feche e abra de novo, aceitando o aviso do Windows.");
        }
        else if (!SensorService.IsPawnIoInstalled())
        {
            ShowWarning("Falta o driver PawnIO, então a temperatura do processador e da placa-mãe não aparece.");
            PawnIoButton.Visibility = File.Exists(PawnIoSetupPath) ? Visibility.Visible : Visibility.Collapsed;
        }

        Loaded += async (_, _) =>
        {
            await _updater.CheckAsync();
            _updateTimer.Tick += async (_, _) => await _updater.CheckAsync();
            _updateTimer.Start();
        };
        Closing += (_, e) =>
        {
            // Closing the window keeps the Sensora in the tray, with the temperature on its icon.
            if (_exiting || _tray is null) return;
            e.Cancel = true;
            Hide();
            if (!_hintShown)
            {
                _hintShown = true;
                _tray.ShowHint("O Sensora continua aberto",
                    "A temperatura fica no ícone da bandeja. Para fechar de vez, clique nele com o botão direito e escolha Sair.");
            }
        };
        Closed += (_, _) =>
        {
            _tray?.Dispose();
            _timer.Stop();
            _updateTimer.Stop();
            _service?.Dispose();
            _updater.ApplyOnExit();
        };
    }

    // ---------- updates ----------

    private async void CheckUpdates_Click(object sender, RoutedEventArgs e) => await _updater.CheckNowAsync();

    private async void UpdateButton_Click(object sender, RoutedEventArgs e)
    {
        if (_updater.State == UpdateState.Ready)
        {
            _exiting = true;
            _updater.RestartNow();
            return;
        }

        try
        {
            if (!await _updater.DownloadAsync()) return;
        }
        catch (Exception ex)
        {
            await ShowDialogAsync("", "Não deu pra baixar",
                $"A atualização não foi baixada. Confira a internet e tente de novo.\n\n{ex.Message}", "Ok");
            return;
        }

        bool restart = await ShowDialogAsync("", "Atualização pronta",
            $"A versão {_updater.NewVersion} já foi baixada. Reinicie o Sensora para terminar de atualizar.\n\n" +
            "Se preferir, ela é instalada sozinha quando você fechar o app.",
            "Reiniciar agora", "Depois");
        if (restart)
        {
            _exiting = true;
            _updater.RestartNow();
        }
    }

    // ---------- in-app dialog ----------

    private TaskCompletionSource<bool>? _dialog;

    /// <summary>Shows the app's own dialog and returns true for the primary button, false for the other one (or Esc).</summary>
    private Task<bool> ShowDialogAsync(string glyph, string title, string text, string primary, string? secondary = null)
    {
        _dialog?.TrySetResult(false);
        _dialog = new TaskCompletionSource<bool>();

        DialogCard.Background = (Brush?)(TryFindResource("SolidBackgroundFillColorBaseBrush")
                                         ?? TryFindResource("ApplicationBackgroundBrush"))
                                ?? new SolidColorBrush(Color.FromRgb(0x2B, 0x2B, 0x2B));
        DialogGlyph.Text = glyph;
        DialogTitle.Text = title;
        DialogText.Text = text;
        DialogPrimary.Content = primary;
        DialogSecondary.Content = secondary;
        DialogSecondary.Visibility = secondary is null ? Visibility.Collapsed : Visibility.Visible;

        DialogLayer.Opacity = 0;
        DialogLayer.Visibility = Visibility.Visible;
        var duration = TimeSpan.FromMilliseconds(160);
        DialogLayer.BeginAnimation(OpacityProperty, new System.Windows.Media.Animation.DoubleAnimation(1, duration));
        DialogShift.BeginAnimation(TranslateTransform.YProperty,
            new System.Windows.Media.Animation.DoubleAnimation(12, 0, duration)
            { EasingFunction = new System.Windows.Media.Animation.CubicEase { EasingMode = System.Windows.Media.Animation.EasingMode.EaseOut } });
        DialogPrimary.Focus();
        return _dialog.Task;
    }

    private void CloseDialog(bool result)
    {
        DialogLayer.Visibility = Visibility.Collapsed;
        _dialog?.TrySetResult(result);
    }

    private void DialogPrimary_Click(object sender, RoutedEventArgs e) => CloseDialog(true);
    private void DialogSecondary_Click(object sender, RoutedEventArgs e) => CloseDialog(false);

    protected override void OnPreviewKeyDown(System.Windows.Input.KeyEventArgs e)
    {
        if (DialogLayer.Visibility == Visibility.Visible && e.Key == System.Windows.Input.Key.Escape)
        {
            CloseDialog(false);
            e.Handled = true;
        }
        base.OnPreviewKeyDown(e);
    }

    // ---------- PawnIO ----------

    private static string PawnIoSetupPath => System.IO.Path.Combine(AppContext.BaseDirectory, "PawnIO_setup.exe");

    private async void PawnIoButton_Click(object sender, RoutedEventArgs e)
    {
        PawnIoButton.IsEnabled = false;
        WarningText.Text = "Instalando o PawnIO…";
        try
        {
            // The app already runs as administrator, so the driver installer needs no extra prompt.
            using var setup = System.Diagnostics.Process.Start(PawnIoSetupPath, "-install -silent");
            await setup!.WaitForExitAsync();
        }
        catch (Exception ex)
        {
            WarningText.Text = $"Não deu pra instalar o PawnIO: {ex.Message}";
            PawnIoButton.IsEnabled = true;
            return;
        }

        if (!SensorService.IsPawnIoInstalled())
        {
            WarningText.Text = "O PawnIO não foi instalado. Tente de novo.";
            PawnIoButton.IsEnabled = true;
            return;
        }

        // The sensor library only picks the driver up at start, so reopen the app.
        System.Diagnostics.Process.Start(Environment.ProcessPath!);
        ExitApp();
    }

    /// <summary>Reads the system and starts the sensors. Called by Program while the opening screen is up.</summary>
    public async Task LoadAsync()
    {
        try
        {
            (_info, _service) = await Task.Run(() => (SystemInfo.Load(), new SensorService()));
            BuildPages(_info);
            StartTray();
            _timer.Tick += async (_, _) => await RefreshAsync();
            await RefreshAsync();
            _timer.Start();
        }
        catch (Exception ex)
        {
            ShowWarning(ex.Message);
        }
    }

    private void BuildPages(SystemInfo info)
    {
        _summary = new SummaryPage(info);
        _pages.Add(_summary);
        AddCategory(new CategoryPage("os", "Sistema", "os", info.OsLines));
        AddCategory(new CategoryPage("cpu", "Processador", "cpu", info.CpuLines));
        AddCategory(new CategoryPage("ram", "Memória", "ram", info.RamLines));
        AddCategory(new CategoryPage("board", "Placa-mãe", "board", info.BoardLines));
        AddCategory(new CategoryPage("gpu", "Placa de vídeo", "gpu", info.GpuLines));
        AddCategory(new CategoryPage("disk", "Armazenamento", "disk", info.DiskLines));
        AddCategory(new CategoryPage("optical", "Unidades ópticas", "optical", info.OpticalLines));
        AddCategory(new CategoryPage("audio", "Áudio", "audio", info.AudioLines));
        AddCategory(new CategoryPage("peripherals", "Periféricos", "peripherals", info.PeripheralLines));
        AddCategory(new CategoryPage("network", "Rede", "network", info.NetworkLines) { Speed = new SpeedTest() });

        // Parts without sensors go at the end of the summary, like Speccy's.
        _summary.Items.Add(Static(new SummaryItem("optical", "Unidades ópticas", "optical", info.OpticalSummary, "")));
        if (info.AudioSummary.Length > 0)
            _summary.Items.Add(Static(new SummaryItem("audio", "Áudio", "audio", info.AudioSummary, "")));
        if (info.NetworkSummary.Length > 0)
            _summary.Items.Add(Static(new SummaryItem("network", "Rede", "network", info.NetworkSummary, info.NetworkDetail)));
        Nav.SelectedIndex = 0;
    }

    /// <summary>Clicking a temperature's meter opens or closes its graph, like Speccy.</summary>
    private void Meter_Click(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        if ((sender as FrameworkElement)?.DataContext is Gauge gauge) gauge.IsGraphOpen = !gauge.IsGraphOpen;
        e.Handled = true;
    }

    private async void SpeedTest_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.DataContext is SpeedTest test) await test.RunAsync();
    }

    private void AddCategory(CategoryPage page)
    {
        _categories[page.Key] = page;
        _pages.Add(page);
    }

    private async Task RefreshAsync()
    {
        if (_busy || _service is null) return;
        _busy = true;
        try
        {
            IReadOnlyList<HardwareReading> readings = await Task.Run(_service.Read);
            Apply(readings);
        }
        catch (Exception ex)
        {
            ShowWarning($"Falha na última leitura dos sensores: {ex.Message}");
        }
        finally
        {
            _busy = false;
        }
    }

    /// <summary>Updates everything in place, so the screen doesn't flicker every second.</summary>
    private void Apply(IReadOnlyList<HardwareReading> readings)
    {
        if (_summary is null || _info is null) return;

        if (_info.BootTime is DateTime boot)
        {
            TimeSpan up = DateTime.Now - boot;
            _summary.Uptime = $"Ligado há {(int)up.TotalHours} h {up.Minutes:00} min";
        }

        foreach (HardwareReading hw in readings)
        {
            if (Presentation.CategoryOf(hw) is not { } category) continue;

            var rows = Presentation.Rows(hw, detailed: true).ToList();
            var (headline, caption) = Presentation.Headline(hw);
            if (rows.Count == 0 && headline == Reading.Empty) continue;

            UpdateCard(_categories[category], hw, rows, headline, caption);
            UpdateSummary(category, hw, headline);
        }
        UpdateTray();
    }

    // ---------- tray ----------

    private void StartTray()
    {
        _tray = new TrayIcon();
        _tray.OpenRequested += ShowFromTray;
        _tray.ExitRequested += ExitApp;
        _tray.CheckUpdatesRequested += async () =>
        {
            ShowFromTray();
            await _updater.CheckNowAsync();
        };
    }

    private void ShowFromTray()
    {
        Show();
        if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal;
        Activate();
    }

    private void ExitApp()
    {
        _exiting = true;
        Application.Current.Shutdown();
    }

    /// <summary>Processor temperature on the tray icon (graphics card if the processor has none); both in the tooltip.</summary>
    private void UpdateTray()
    {
        if (_tray is null || _summary is null) return;
        SummaryItem? cpu = _summary.Items.FirstOrDefault(i => i.Key == "cpu" && i.HasBar);
        SummaryItem? gpu = _summary.Items.FirstOrDefault(i => i.Key == "gpu" && i.HasBar);
        SummaryItem? shown = cpu ?? gpu;
        var lines = new List<string> { "Sensora" };
        if (cpu is not null) lines.Add($"Processador: {cpu.Display}");
        if (gpu is not null) lines.Add($"Placa de vídeo: {gpu.Display}");
        _tray.Update(shown?.Bar, shown?.Level ?? HeatLevel.None, string.Join("\n", lines));
    }

    private void UpdateCard(CategoryPage page, HardwareReading hw, List<(string Key, string Name, Reading Reading)> rows,
                            Reading headline, string caption)
    {
        HardwareCard? card = page.Cards.FirstOrDefault(c => c.Key == hw.Key);
        if (card is null)
        {
            string subtitle = hw.Type == HardwareType.Storage ? _info!.DiskDetailFor(hw.Name) : "";
            card = new HardwareCard(hw.Key, hw.Type == HardwareType.Memory ? "Memória RAM" : hw.Name.Trim(), subtitle);
            page.Cards.Add(card);
        }

        card.Apply(headline);
        card.Caption = caption;

        for (int i = 0; i < rows.Count; i++)
        {
            var (key, name, reading) = rows[i];
            SensorRow? row = card.Rows.FirstOrDefault(r => r.Key == key);
            if (row is null)
            {
                row = new SensorRow(key, name);
                card.Rows.Insert(Math.Min(i, card.Rows.Count), row);
            }
            row.Apply(reading);
        }

        var keep = rows.Select(r => r.Key).ToHashSet();
        foreach (SensorRow stale in card.Rows.Where(r => !keep.Contains(r.Key)).ToList())
            card.Rows.Remove(stale);
    }

    private static readonly string[] SummaryOrder = ["cpu", "ram", "board", "gpu", "disk", "optical", "audio", "network"];

    private void UpdateSummary(string category, HardwareReading hw, Reading headline)
    {
        SystemInfo info = _info!;
        string key = category == "disk" ? hw.Key : category;

        SummaryItem? item = _summary!.Items.FirstOrDefault(i => i.Key == key);
        if (item is null)
        {
            item = category switch
            {
                "cpu" => new SummaryItem(key, "Processador", "cpu", Or(info.CpuName, hw.Name), info.CpuDetail),
                "ram" => new SummaryItem(key, "Memória", "ram", Or(info.RamSummary, "Memória RAM"), info.RamDetail),
                "board" => new SummaryItem(key, "Placa-mãe", "board", Or(info.BoardName, hw.Name), info.BiosDetail),
                "gpu" => new SummaryItem(key, "Placa de vídeo", "gpu", Or(info.GpuName, hw.Name), info.GpuDetail),
                _ => new SummaryItem(key, "Armazenamento", "disk", hw.Name.Trim(), info.DiskDetailFor(hw.Name)),
            };
            int rank = Array.IndexOf(SummaryOrder, category);
            int index = _summary.Items.TakeWhile(i => Array.IndexOf(SummaryOrder, CategoryKey(i)) <= rank).Count();
            _summary.Items.Insert(index, item);
        }

        // The Super I/O "CPU Core" probe is the socket, not the board itself, so the board row shows no number.
        item.Apply(category == "board" ? new Reading("", null, HeatLevel.None) : headline);
    }

    private static string CategoryKey(SummaryItem item) => item.Category switch
    {
        "Processador" => "cpu", "Memória" => "ram", "Placa-mãe" => "board", "Placa de vídeo" => "gpu",
        "Unidades ópticas" => "optical", "Áudio" => "audio", "Rede" => "network", _ => "disk",
    };

    /// <summary>A summary row with no live reading (no dash, no meter).</summary>
    private static SummaryItem Static(SummaryItem item)
    {
        item.Apply(new Reading("", null, HeatLevel.None));
        return item;
    }

    private static string Or(string value, string fallback) => string.IsNullOrWhiteSpace(value) ? fallback.Trim() : value;

    private void ShowWarning(string text)
    {
        WarningText.Text = text;
        WarningBanner.Visibility = Visibility.Visible;
    }
}

/// <summary>Green / amber / red for temperatures; the theme's accent colour for everything else.</summary>
public sealed class LevelToBrushConverter : IValueConverter
{
    private static readonly Brush Ok = Freeze(new SolidColorBrush(Color.FromRgb(0xE8, 0xC4, 0x10)));
    private static readonly Brush Warm = Freeze(new SolidColorBrush(Color.FromRgb(0xE0, 0x8E, 0x00)));
    private static readonly Brush Hot = Freeze(new SolidColorBrush(Color.FromRgb(0xD1, 0x34, 0x38)));

    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) => value switch
    {
        HeatLevel.Ok => Ok,
        HeatLevel.Warm => Warm,
        HeatLevel.Hot => Hot,
        _ => Application.Current.TryFindResource("AccentFillColorDefaultBrush") ?? SystemColors.HighlightBrush,
    };

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => throw new NotSupportedException();

    private static Brush Freeze(Brush b) { b.Freeze(); return b; }
}

/// <summary>Turns a section key ("cpu", "ram"…) into its colour icon from Icons.xaml.</summary>
public sealed class IconConverter : IValueConverter
{
    public object? Convert(object value, Type targetType, object parameter, CultureInfo culture) =>
        value is string key ? Application.Current.TryFindResource($"Icon.{key}") : null;

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => throw new NotSupportedException();
}