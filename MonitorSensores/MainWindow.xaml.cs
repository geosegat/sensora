using System.Collections.ObjectModel;
using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Data;
using System.Windows.Media;
using System.Windows.Threading;
using LibreHardwareMonitor.Hardware;

namespace MonitorSensores;

public partial class MainWindow : Window
{
    private readonly ObservableCollection<Page> _pages = [];
    private readonly Dictionary<string, CategoryPage> _categories = [];
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromSeconds(Settings.Current.RefreshSeconds) };
    private SummaryPage? _summary;
    private OptionsPage? _options;
    private SystemInfo? _info;
    private SensorService? _service;
    private IReadOnlyList<HardwareReading> _last = [];
    private bool _busy;

    private TrayIcon? _tray;
    private readonly System.Windows.Threading.DispatcherTimer _trimTimer = new() { Interval = TimeSpan.FromSeconds(5) };
    private readonly HistoryStore _history = new();
    private int _hotReadings;
    private DateTime _lastAlert = DateTime.MinValue;
    private WidgetWindow? _widget;
    private FpsMeter? _fps;
    private readonly Hotkey _hotkey = new();
    private bool _choosingHotkey;
    private readonly MatchesPage _matches = new();
    private MatchWatcher? _watcher;
    private readonly AppUsage _appUsage = new();
    private bool _usageOnScreen;
    private bool _exiting;      // true once the app is really closing, not just going to the tray
    private bool _hintShown;

    private readonly Updater _updater = new();
    private readonly UsageCounter _usage;
    private readonly DispatcherTimer _updateTimer = new() { Interval = TimeSpan.FromHours(4) };

    public MainWindow()
    {
        InitializeComponent();
        _usage = new UsageCounter(_updater.CurrentVersion, _updater.IsInstalled);
        UsageItem.Visibility = _usage.IsAvailable ? Visibility.Visible : Visibility.Collapsed;
        // Hidden in the tray: give memory back 5 s after hiding, then every 5 minutes.
        _trimTimer.Tick += (_, _) => { Memory.Trim(); _trimTimer.Interval = TimeSpan.FromMinutes(5); };
        IsVisibleChanged += (_, _) =>
        {
            _trimTimer.Stop();
            if (IsVisible)
            {
                Dispatcher.BeginInvoke(ShowNewsOnce, DispatcherPriority.Loaded);
                return;
            }
            _trimTimer.Interval = TimeSpan.FromSeconds(5);
            _trimTimer.Start();
        };
        StateChanged += (_, _) => SyncAppUsage();
        Nav.ItemsSource = _pages;
        UpdatePanel.DataContext = _updater;

        if (!IsAdmin)
        {
            ShowWarning(L.English
                ? "Sensora is running without administrator rights, so some temperatures don't show. Close it and open it again, accepting the Windows prompt."
                : "O Sensora está aberto sem permissão de administrador, então algumas temperaturas não aparecem. " +
                  "Feche e abra de novo, aceitando o aviso do Windows.");
        }
        // A missing PawnIO is installed by LoadAsync, before the sensors start.

        _usage.Apply();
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
            _widget?.Close();
            _hotkey.Dispose();
            _watcher?.CloseAll(MatchLimit, _fps);   // the Sensora closed with the game still open: keep what it has
            _fps?.Dispose();
            _appUsage.Dispose();
            _timer.Stop();
            _updateTimer.Stop();
            _usage.Dispose();
            _service?.Dispose();
            _updater.ApplyOnExit();
        };
    }

    // ---------- updates ----------

    /// <summary>
    /// After an update, says what changed, once. It waits for the window to be opened, so a Sensora that starts
    /// in the tray doesn't interrupt anything. A new install has nothing to compare with and shows nothing.
    /// </summary>
    private async void ShowNewsOnce()
    {
        string version = _updater.CurrentVersion;
        if (!_updater.IsInstalled || Settings.Current.LastVersion == version || DialogLayer.Visibility == Visibility.Visible) return;
        var news = Settings.HadFile ? WhatsNew.Since(Settings.Current.LastVersion, version) : [];
        Settings.Current.LastVersion = version;
        Settings.Save();
        if (news.Count > 0) await ShowNewsAsync(version, news);
    }

    private async Task ShowNewsAsync(string version, IReadOnlyList<VersionNotes> news)
    {
        Task<bool> closed = ShowDialogAsync("\uE734", L.English ? $"What's new in {version}" : $"Novidades da versão {version}", "",
            L.T("Entendi"), L.T("Ver todas as versões"));
        DialogText.Inlines.AddRange(WhatsNew.ToInlines(news));
        _newsOpen = true;
        await closed;
        _newsOpen = false;
    }

    private bool _newsOpen;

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
            await ShowDialogAsync("", L.T("Não deu pra baixar"),
                L.T("A atualização não foi baixada. Confira a internet e tente de novo.") + $"\n\n{ex.Message}", "Ok");
            return;
        }

        bool restart = await ShowDialogAsync("", L.T("Atualização pronta"),
            L.T($"A versão {_updater.NewVersion} já foi baixada. Reinicie o Sensora para terminar de atualizar.") + "\n\n" +
            L.T("Se preferir, ela é instalada sozinha quando você fechar o app."),
            L.T("Reiniciar agora"), L.T("Depois"));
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
        DialogScroll.MaxHeight = Math.Max(120, ActualHeight - 230);   // long text scrolls, so the buttons stay in view
        DialogScroll.ScrollToTop();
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
    private void DialogSecondary_Click(object sender, RoutedEventArgs e)
    {
        if (_newsOpen)
        {
            // The news stay open behind the browser; only "Entendi" (or Esc) closes them.
            OpenLink(VersionsPage);
            return;
        }
        CloseDialog(false);
    }

    protected override void OnPreviewKeyDown(System.Windows.Input.KeyEventArgs e)
    {
        if (DialogLayer.Visibility == Visibility.Visible && e.Key == System.Windows.Input.Key.Escape)
        {
            CloseDialog(false);
            e.Handled = true;
        }
        else if (_choosingHotkey) ChooseHotkey(e);
        base.OnPreviewKeyDown(e);
    }

    // ---------- PawnIO ----------

    private static string PawnIoSetupPath => System.IO.Path.Combine(AppContext.BaseDirectory, "PawnIO_setup.exe");

    private static bool IsAdmin =>
        new System.Security.Principal.WindowsPrincipal(System.Security.Principal.WindowsIdentity.GetCurrent())
            .IsInRole(System.Security.Principal.WindowsBuiltInRole.Administrator);

    /// <summary>
    /// Installs PawnIO quietly when it is missing, while the opening screen is up. It must run before the
    /// sensors start: the sensor library only picks the driver up then. If it fails, the warning offers the button.
    /// </summary>
    private async Task EnsurePawnIoAsync()
    {
        if (!IsAdmin || SensorService.IsPawnIoInstalled()) return;
        bool hasSetup = File.Exists(PawnIoSetupPath);
        if (hasSetup)
        {
            try { await SensorService.InstallPawnIoAsync(PawnIoSetupPath); }
            catch { /* the button below lets the user try again */ }
            if (SensorService.IsPawnIoInstalled()) return;
        }
        ShowWarning(L.T("Falta o driver PawnIO, então a temperatura do processador e da placa-mãe não aparece."));
        PawnIoButton.Visibility = hasSetup ? Visibility.Visible : Visibility.Collapsed;
    }

    private async void PawnIoButton_Click(object sender, RoutedEventArgs e)
    {
        PawnIoButton.IsEnabled = false;
        WarningText.Text = L.T("Instalando o PawnIO…");
        try
        {
            await SensorService.InstallPawnIoAsync(PawnIoSetupPath);
        }
        catch (Exception ex)
        {
            WarningText.Text = L.T($"Não deu pra instalar o PawnIO: {ex.Message}");
            PawnIoButton.IsEnabled = true;
            return;
        }

        if (!SensorService.IsPawnIoInstalled())
        {
            WarningText.Text = L.T("O PawnIO não foi instalado. Tente de novo.");
            PawnIoButton.IsEnabled = true;
            return;
        }

        // The sensor library only picks the driver up at start, so reopen the app.
        Restart();
    }

    /// <summary>Reads the system and starts the sensors. Called by Program while the opening screen is up.</summary>
    public async Task LoadAsync()
    {
        try
        {
            await EnsurePawnIoAsync();
            IReadOnlyList<HardwareReading> batteries;
            (_info, _service, batteries) = await Task.Run(() =>
            {
                var (info, service) = (SystemInfo.Load(), new SensorService());
                return (info, service, service.Batteries());
            });
            BuildPages(_info, batteries);
            StartTray();
            StartMatches(_info);
            _hotkey.Pressed += ToggleWidget;
            _hotkey.Set(Settings.Current.WidgetHotkey);
            if (Settings.Current.WidgetOn) ShowWidget();
            _ = PrepareAutostartAsync(_options!);
            _timer.Tick += async (_, _) => await RefreshAsync();
            await RefreshAsync();
            _timer.Start();
        }
        catch (Exception ex)
        {
            ShowWarning(ex.Message);
        }
    }

    private async Task PrepareAutostartAsync(OptionsPage options)
    {
        // Only the installed app, and only as administrator: Windows wants that to create the task.
        if (IsAdmin && _updater.IsInstalled) await options.TurnOnAutostartOnceAsync();
        await options.SyncAutostartAsync();
    }

    private void BuildPages(SystemInfo info, IReadOnlyList<HardwareReading> batteries)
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
        AddCategory(new CategoryPage("network", "Rede", "network", info.NetworkLines) { Speed = new SpeedTest(), Usage = _appUsage });
        if (batteries.Count > 0) AddCategory(new CategoryPage("battery", "Bateria", "battery", Battery.Lines(batteries, info.BatteryCycles)));
        _pages.Add(new HistoryPage(_history));
        _pages.Add(_matches);

        _options = new OptionsPage(
            unitChanged: () => Apply(_last),
            refreshChanged: () => _timer.Interval = TimeSpan.FromSeconds(Settings.Current.RefreshSeconds),
            widgetChanged: SyncWidget,
            languageChanged: ChangeLanguage);
        BuildWidgetMenu();

        BuildSummary(info, batteries);
        Nav.SelectedIndex = 0;
    }

    /// <summary>One section per part, one line per device, like Speccy's summary.</summary>
    private void BuildSummary(SystemInfo info, IReadOnlyList<HardwareReading> batteries)
    {
        var s = _summary!.Sections;
        SummarySection Section(string key, string name) { var sec = new SummarySection(key, name); s.Add(sec); return sec; }
        void Detail(SummarySection sec, string text) { if (!string.IsNullOrWhiteSpace(text)) sec.Add("", text); }

        var cpu = Section("cpu", "Processador");
        cpu.Add("cpu", Or(info.CpuName, L.T("Processador")));
        Detail(cpu, info.CpuDetail);

        var ram = Section("ram", "Memória");
        ram.Add("", Or(info.RamSummary, L.T("Memória RAM")));
        Detail(ram, info.RamDetail);

        var board = Section("board", "Placa-mãe");
        board.Add("", Or(info.BoardName, L.T("Placa-mãe")));
        Detail(board, info.BiosDetail);

        var gpu = Section("gpu", "Placa de vídeo");
        for (int i = 0; i < info.MonitorSummaries.Count; i++)
        {
            // Windows gives one current resolution; it belongs to the monitor only when there is just one.
            string res = info.MonitorSummaries.Count == 1 && info.Resolution.Length > 0 ? $" ({info.Resolution})" : "";
            gpu.Add("", info.MonitorSummaries[i] + res);
        }
        if (info.GpuName.Length > 0)
            gpu.Add("gpu", info.GpuMemory.Length > 0 ? $"{info.GpuName} ({info.GpuMemory})" : info.GpuName);

        var disk = Section("disk", "Armazenamento");
        foreach (var (model, text) in info.DiskSummaries) disk.Add("disk:" + model.Trim(), text);

        Section("optical", "Unidades ópticas").Add("", info.OpticalSummary);
        if (info.AudioSummary.Length > 0) Section("audio", "Áudio").Add("", info.AudioSummary);
        if (info.NetworkSummary.Length > 0)
        {
            var net = Section("network", "Rede");
            net.Add("", info.NetworkSummary);
            Detail(net, info.NetworkDetail);
        }
        if (batteries.Count > 0)
        {
            var battery = Section("battery", "Bateria");
            foreach (HardwareReading b in batteries) battery.Add("battery:" + b.Key, Battery.Summary(b));
        }
    }

    /// <summary>Clicking a part in the summary opens its page, like Speccy.</summary>
    private void SummaryGo_Click(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        if ((sender as FrameworkElement)?.Tag is string key && _categories.TryGetValue(key, out CategoryPage? page))
        {
            Nav.SelectedItem = page;
            Nav.ScrollIntoView(page);
            e.Handled = true;
        }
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

    /// <summary>The list by app measures only while it can be seen: page open, window not hidden or minimized.</summary>
    private void AppUsage_IsVisibleChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        // The same template serves every page, so the page itself tells whether the list is really there.
        _usageOnScreen = (bool)e.NewValue && Nav.SelectedItem is CategoryPage { Usage: not null };
        SyncAppUsage();
    }

    private void SyncAppUsage() => _appUsage.SetVisible(_usageOnScreen && WindowState != WindowState.Minimized);

    private void AppUsageOpen_Click(object sender, RoutedEventArgs e) => _appUsage.ToggleOpen();

    private void AppUsageMore_Click(object sender, RoutedEventArgs e) => _appUsage.ToggleAll();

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
            _last = readings;
            Apply(readings);
            var values = Values(readings);
            _history.Add(values, DateTime.Now);
            CheckAlert(values);
        }
        catch (Exception ex)
        {
            ShowWarning(L.T($"Falha na última leitura dos sensores: {ex.Message}"));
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
            _summary.Uptime = L.T($"Ligado há {(int)up.TotalHours} h {up.Minutes:00} min");
        }

        foreach (HardwareReading hw in readings)
        {
            if (Presentation.CategoryOf(hw) is not { } category || !_categories.ContainsKey(category)) continue;

            var rows = Presentation.Rows(hw, detailed: true).ToList();
            var (headline, caption) = Presentation.Headline(hw);
            if (rows.Count == 0 && headline == Reading.Empty) continue;

            UpdateCard(_categories[category], hw, rows, headline, caption);
            UpdateSummary(category, hw, headline);
        }

        var values = Values(readings);
        double? average = AverageTemp(values);
        UpdateTray(values, average);
        if (Settings.Current.MatchSummaries) _watcher?.Tick(values, MatchLimit, () => _fps ??= new FpsMeter());
        _matches.ShowLive(_watcher?.Current);
        UpdateWidget(values, average);
    }

    /// <summary>What the widget and the tray use: temperatures in °C and usages in %.</summary>
    private static Dictionary<string, double> Values(IReadOnlyList<HardwareReading> readings)
    {
        var v = new Dictionary<string, double>();
        foreach (HardwareReading hw in readings)
        {
            switch (Presentation.CategoryOf(hw))
            {
                case "cpu":
                    if (Presentation.Headline(hw).Reading.Bar is double cpuT && !v.ContainsKey("cpu-temp")) v["cpu-temp"] = Celsius(hw);
                    if (Load(hw, "CPU Total") is double cpuL) v.TryAdd("cpu-load", cpuL);
                    break;
                case "gpu":
                    if (Presentation.Headline(hw).Reading.Bar is not null && !v.ContainsKey("gpu-temp")) v["gpu-temp"] = Celsius(hw);
                    if (Load(hw, "GPU Core") is double gpuL) v.TryAdd("gpu-load", gpuL);
                    break;
                case "ram":
                    if (Load(hw, "Memory") is double ramL) v.TryAdd("ram-load", ramL);
                    break;
                case "disk":
                    if (Presentation.Headline(hw).Reading.Bar is not null)
                    {
                        double t = Celsius(hw);
                        v["disk-temp"] = v.TryGetValue("disk-temp", out double max) ? Math.Max(max, t) : t;
                    }
                    break;
            }
        }
        return v;
    }

    /// <summary>The card's headline temperature, in °C (the Reading's text may be in °F).</summary>
    private static double Celsius(HardwareReading hw)
    {
        string[] preferred = hw.Type switch
        {
            HardwareType.Cpu => ["CPU Package", "Core Max"],
            _ => ["GPU Core", "Temperature"],
        };
        var temps = hw.Sensors.Where(s => s.Type == SensorType.Temperature && Presentation.Show(hw, s, true)).ToList();
        SensorReading? s = preferred.Select(n => temps.FirstOrDefault(t => t.Name == n)).FirstOrDefault(t => t is not null) ?? temps.FirstOrDefault();
        return s?.Value ?? 0;
    }

    private static double? Load(HardwareReading hw, string name) =>
        hw.Sensors.FirstOrDefault(s => s.Type == SensorType.Load && s.Name == name)?.Value;

    /// <summary>Average of the processor and graphics card temperatures (whichever exist).</summary>
    private static double? AverageTemp(IReadOnlyDictionary<string, double> v)
    {
        var temps = new[] { "cpu-temp", "gpu-temp" }.Where(v.ContainsKey).Select(k => v[k]).ToList();
        return temps.Count > 0 ? temps.Average() : null;
    }

    // ---------- tray ----------

    private void StartTray()
    {
        _tray = new TrayIcon();
        _tray.OpenRequested += ShowFromTray;
        _tray.ExitRequested += ExitApp;
        _tray.WidgetToggleRequested += ToggleWidget;
        _tray.CheckUpdatesRequested += async () =>
        {
            ShowFromTray();
            await _updater.CheckNowAsync();
        };
        _tray.GameModeToggleRequested += () => SetGameMode(!Settings.Current.WidgetGameMode);
        _tray.WidgetChecked = Settings.Current.WidgetOn;
        _tray.GameModeChecked = Settings.Current.WidgetGameMode;
    }

    public void ShowFromTray()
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

    private void Restart()
    {
        System.Diagnostics.Process.Start(Environment.ProcessPath!);
        ExitApp();
    }

    private void UpdateTray(IReadOnlyDictionary<string, double> v, double? average)
    {
        if (_tray is null) return;
        var lines = new List<string> { "Sensora" };
        if (v.TryGetValue("cpu-temp", out double cpu)) lines.Add($"{L.T("Processador")}: {L.Temp(cpu)}");
        if (v.TryGetValue("gpu-temp", out double gpu)) lines.Add($"{L.T("Placa de vídeo")}: {L.Temp(gpu)}");
        if (average is double a && lines.Count > 2) lines.Add($"{L.T("Média")}: {L.Temp(a)}");
        _tray.Update(average, string.Join("\n", lines));
    }

    // ---------- widget ----------

    /// <summary>Opens, closes or updates the widget to match the options.</summary>
    private void SyncWidget()
    {
        if (Settings.Current.WidgetOn) ShowWidget();
        else if (_widget is not null)
        {
            _widget.Close();
            _widget = null;
        }
        _widget?.ApplySettings();
        var values = Values(_last);
        UpdateWidget(values, AverageTemp(values));
        if (_tray is not null) _tray.WidgetChecked = Settings.Current.WidgetOn;
    }

    /// <summary>From the tray or the keyboard shortcut.</summary>
    private void ToggleWidget()
    {
        Settings.Current.WidgetOn = !Settings.Current.WidgetOn;
        Settings.Save();
        SyncWidget();
        _options?.Refresh();
    }

    /// <summary>New readings for the widget. The frames are only counted while the widget shows the FPS or a game is open.</summary>
    private void UpdateWidget(Dictionary<string, double> values, double? average)
    {
        if (_widget is not null && Settings.Current.WidgetItems.Contains("fps"))
        {
            _fps ??= new FpsMeter();
            if (_fps.Read() is double fps) values["fps"] = fps;
        }
        else if (_watcher?.IsRecording != true)
        {
            _fps?.Dispose();
            _fps = null;
        }
        _widget?.Update(values, average);
    }

    private void ShowWidget()
    {
        if (_widget is not null) return;
        _widget = new WidgetWindow();
        _widget.OpenRequested += ShowFromTray;
        _widget.OnTopChanged += () => _options?.Refresh();
        _widget.GameModeChanged += () => { if (_tray is not null) _tray.GameModeChecked = Settings.Current.WidgetGameMode; };
        _widget.ClosedByUser += () =>
        {
            Settings.Current.WidgetOn = false;
            Settings.Save();
            SyncWidget();
            _options?.Refresh();
        };
        _widget.Show();
    }

    // ---------- temperature alert ----------

    /// <summary>
    /// A notification when the processor or graphics card stays at or above the chosen limit for 5 seconds,
    /// at most once every 10 minutes so it does not nag during a long match.
    /// </summary>
    private void CheckAlert(IReadOnlyDictionary<string, double> v)
    {
        int limit = Settings.Current.AlertCelsius;
        if (limit <= 0 || _tray is null) return;
        var hot = new[] { ("cpu-temp", "Processador"), ("gpu-temp", "Placa de vídeo") }
            .Where(p => v.TryGetValue(p.Item1, out double t) && t >= limit)
            .Select(p => $"{L.T(p.Item2)}: {L.Temp(v[p.Item1])}")
            .ToList();
        if (hot.Count == 0) { _hotReadings = 0; return; }
        if (++_hotReadings * Settings.Current.RefreshSeconds < 5) return;
        if (DateTime.Now - _lastAlert < TimeSpan.FromMinutes(10)) return;
        _lastAlert = DateTime.Now;
        string text = string.Join("\n", hot) + "\n" + (L.English ? $"Above your {L.Temp(limit)} limit." : $"Acima do limite de {L.Temp(limit)} que você escolheu.");
        _tray.ShowAlert(L.T("Temperatura alta"), text);
    }

    private void Alert_Click(object sender, RoutedEventArgs e)
    {
        Settings.Current.AlertCelsius = int.Parse((string)((FrameworkElement)sender).Tag);
        Settings.Save();
        _hotReadings = 0;
        _lastAlert = DateTime.MinValue;
    }

    // ---------- widget shortcut ----------

    private async void Hotkey_Click(object sender, RoutedEventArgs e) => await SetHotkeyAsync((string)((FrameworkElement)sender).Tag);

    private async Task SetHotkeyAsync(string shortcut)
    {
        if (!_hotkey.Set(shortcut))
        {
            _hotkey.Set(Settings.Current.WidgetHotkey);
            await ShowDialogAsync("\uE765", Hotkey.Show(shortcut), L.T("Outro programa já usa esse atalho. Escolha outro."), "Ok");
            return;
        }
        Settings.Current.WidgetHotkey = shortcut;
        Settings.Save();
    }

    /// <summary>A dialog that shows the keys as they are pressed (see OnPreviewKeyDown) and keeps the last valid ones.</summary>
    private async void HotkeyChoose_Click(object sender, RoutedEventArgs e)
    {
        string how = L.T("Aperte as teclas que você quer usar pra ligar e desligar o widget.") + "\n\n" +
                     L.T("Junte Ctrl, Alt ou Shift com outra tecla, tipo Ctrl + Shift + F10. Vale em qualquer lugar do Windows, também dentro do jogo.");
        _hotkey.Set("");   // the current one has to reach the dialog too
        Task<bool> closed = ShowDialogAsync("\uE765", L.T("Atalho do widget"), how, L.T("Usar"), L.T("Cancelar"));
        _chosenHotkey = null;
        _choosingHotkey = true;
        DialogPrimary.IsEnabled = false;
        bool use = await closed;
        _choosingHotkey = false;
        DialogPrimary.IsEnabled = true;
        await SetHotkeyAsync(use && _chosenHotkey is not null ? _chosenHotkey : Settings.Current.WidgetHotkey);
    }

    private string? _chosenHotkey;

    private void ChooseHotkey(System.Windows.Input.KeyEventArgs e)
    {
        var key = e.Key == System.Windows.Input.Key.System ? e.SystemKey : e.Key;
        if (Hotkey.From(System.Windows.Input.Keyboard.Modifiers, key) is not { } shortcut) return;
        _chosenHotkey = shortcut;
        DialogTitle.Text = Hotkey.Show(shortcut);
        DialogPrimary.IsEnabled = true;
        e.Handled = true;
    }

    // ---------- matches ----------

    /// <summary>The limit of the temperature alert; with the alert off, its usual 90 °C.</summary>
    private static int MatchLimit => Settings.Current.AlertCelsius > 0 ? Settings.Current.AlertCelsius : 90;

    private void StartMatches(SystemInfo info)
    {
        _watcher = new MatchWatcher(string.Join(" · ", new[] { info.CpuName, info.GpuName }.Where(n => !string.IsNullOrWhiteSpace(n)).Select(GameFinder.ShortPart)));
        _watcher.Finished += async match =>
        {
            _matches.Add(match);
            await FullScreenOverAsync();
            if (_exiting) return;
            string temps = string.Join(" · ", new[] { ("Processador", match.CpuMax), ("Placa de vídeo", match.GpuMax) }
                .Where(t => t.Item2 is not null).Select(t => $"{L.T(t.Item1)}: {(L.English ? "up to" : "até")} {L.Temp(t.Item2!.Value)}"));
            string fps = match.AverageFps is double a && match.LowFps is double low
                ? L.English ? $"{a:0} FPS on average, {low:0} in the worst drops" : $"{a:0} FPS em média, {low:0} nas piores quedas" : "";
            string text = string.Join("\n", new[] { fps, temps, match.LimitText }.Where(s => s.Length > 0));
            _tray?.ShowMatch($"{L.T("Resumo da partida")}: {match.Game}", text, () => { ShowFromTray(); Nav.SelectedItem = _matches; });
        };
    }

    /// <summary>Windows hides notifications while something is in full screen, and a game takes a moment to leave it.</summary>
    private static async Task FullScreenOverAsync()
    {
        const int acceptsNotifications = 5;
        for (int i = 0; i < 20; i++)
        {
            await Task.Delay(1000);
            if (SHQueryUserNotificationState(out int state) != 0 || state == acceptsNotifications) return;
        }
    }

    [System.Runtime.InteropServices.DllImport("shell32.dll")]
    private static extern int SHQueryUserNotificationState(out int state);

    private void MatchNow_Click(object sender, RoutedEventArgs e)
    {
        if (_watcher?.FinishNow(MatchLimit, _fps) is { } match) _matches.Add(match);
        _matches.ShowLive(_watcher?.Current);
    }

    private void Matches_Click(object sender, RoutedEventArgs e)
    {
        Settings.Current.MatchSummaries = MatchesItem.IsChecked;
        Settings.Save();
        if (!MatchesItem.IsChecked) _watcher?.CloseAll(MatchLimit, _fps);
        _matches.OptionChanged();
    }

    private async void MatchCopy_Click(object sender, RoutedEventArgs e)
    {
        if (_matches.Selected is not { } match) return;
        try
        {
            Clipboard.SetImage(MatchCard.Picture(match));
            _matches.Note = L.T("Copiada. É só colar no Discord ou onde quiser.");
        }
        catch (Exception ex)
        {
            await ShowDialogAsync("", L.T("Não deu pra copiar"), ex.Message, "Ok");
        }
    }

    private async void MatchSave_Click(object sender, RoutedEventArgs e)
    {
        if (_matches.Selected is not { } match) return;
        string name = string.Concat(match.Game.Split(Path.GetInvalidFileNameChars()));
        var dialog = new Microsoft.Win32.SaveFileDialog
        {
            FileName = $"{name} {match.Start:yyyy-MM-dd HH-mm}.png",
            Filter = L.T("Imagem") + " (*.png)|*.png",
            InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.MyPictures),
        };
        if (dialog.ShowDialog(this) != true) return;
        try
        {
            MatchCard.Save(match, dialog.FileName);
            _matches.Note = L.T("Salvo em ") + dialog.FileName;
        }
        catch (Exception ex)
        {
            await ShowDialogAsync("", L.T("Não deu pra salvar"), ex.Message, "Ok");
        }
    }

    private async void MatchDelete_Click(object sender, RoutedEventArgs e)
    {
        if (await ShowDialogAsync("\uE74D", L.T("Apagar este resumo?"), L.T("Ele some deste PC e não dá pra recuperar."), L.T("Apagar"), L.T("Cancelar")))
            _matches.DeleteSelected();
    }

    // ---------- widget game mode ----------

    private void SetGameMode(bool on)
    {
        Settings.Current.WidgetGameMode = on;
        if (on)
        {
            Settings.Current.WidgetOn = true;
            if (Settings.Current.WidgetBackground >= 60) Settings.Current.WidgetBackground = 0;
        }
        Settings.Save();
        SyncWidget();
        _options?.Refresh();
        if (_tray is not null) _tray.GameModeChecked = on;
    }

    private void WidgetGame_Click(object sender, RoutedEventArgs e) => SetGameMode(WidgetGameItem.IsChecked);

    private void WidgetGameLook_Click(object sender, RoutedEventArgs e)
    {
        Settings.Current.WidgetGameLines = (string)((FrameworkElement)sender).Tag == "lines";
        Settings.Save();
        _widget?.ApplySettings();
    }

    private void WidgetBack_Click(object sender, RoutedEventArgs e)
    {
        Settings.Current.WidgetBackground = int.Parse((string)((FrameworkElement)sender).Tag);
        Settings.Save();
        _widget?.ApplySettings();
    }

    // ---------- top menu ----------

    /// <summary>Ticks the choices in the menu that just opened, from the current settings.</summary>
    private void Menu_Opened(object sender, RoutedEventArgs e)
    {
        var s = Settings.Current;
        UnitC.IsChecked = s.Unit == TempUnit.Celsius;
        UnitF.IsChecked = s.Unit == TempUnit.Fahrenheit;
        ThemeSystem.IsChecked = s.Theme == "System";
        ThemeLight.IsChecked = s.Theme == "Light";
        ThemeDark.IsChecked = s.Theme == "Dark";
        LangPt.IsChecked = s.Language == "pt";
        LangEn.IsChecked = s.Language == "en";
        Refresh1.IsChecked = s.RefreshSeconds == 1;
        Refresh2.IsChecked = s.RefreshSeconds == 2;
        Refresh5.IsChecked = s.RefreshSeconds == 5;
        AutostartItem.IsChecked = s.StartWithWindows;
        UsageItem.IsChecked = s.CountUsage != false;
        WidgetShowItem.IsChecked = s.WidgetOn;
        WidgetTopItem.IsChecked = s.WidgetOnTop;
        WidgetGameItem.IsChecked = s.WidgetGameMode;
        GameLinesItem.IsChecked = s.WidgetGameLines;
        GameCardItem.IsChecked = !s.WidgetGameLines;
        Back90.IsChecked = s.WidgetBackground == 90; Back60.IsChecked = s.WidgetBackground == 60;
        Back30.IsChecked = s.WidgetBackground == 30; Back0.IsChecked = s.WidgetBackground == 0;
        foreach (var (item, c) in new[] { (Alert80, 80), (Alert85, 85), (Alert90, 90), (Alert95, 95) })
        {
            item.Header = (L.English ? "From " : "A partir de ") + L.Temp(c);
            item.IsChecked = s.AlertCelsius == c;
        }
        Alert0.IsChecked = s.AlertCelsius == 0;
        MatchesItem.IsChecked = s.MatchSummaries;

        bool taken = s.WidgetHotkey.Length > 0 && !_hotkey.IsOn;
        string shown = Hotkey.Show(s.WidgetHotkey) + (taken ? $" ({L.T("em uso por outro programa")})" : "");
        bool own = s.WidgetHotkey.Length > 0 && s.WidgetHotkey != Hotkey.Default;
        HotkeyDefault.Header = own || !taken ? Hotkey.Show(Hotkey.Default) : shown;
        HotkeyDefault.IsChecked = s.WidgetHotkey == Hotkey.Default;
        HotkeyOwn.Visibility = own ? Visibility.Visible : Visibility.Collapsed;
        HotkeyOwn.Header = shown;
        HotkeyOwn.Tag = s.WidgetHotkey;
        HotkeyOwn.IsChecked = own;
        HotkeyOff.IsChecked = s.WidgetHotkey.Length == 0;
        WidgetShowItem.InputGestureText = _hotkey.IsOn ? s.WidgetHotkey : "";
        foreach (var item in _widgetItems) item.IsChecked = s.WidgetItems.Contains((string)item.Tag);
    }

    private readonly HashSet<UIElement> _noSlide = [];
    private static readonly System.Windows.Media.Animation.DoubleAnimation Still = MakeStill();

    private static System.Windows.Media.Animation.DoubleAnimation MakeStill()
    {
        var still = new System.Windows.Media.Animation.DoubleAnimation(0, TimeSpan.Zero);
        still.Freeze();
        return still;
    }

    private void MenuItem_Loaded(object sender, RoutedEventArgs e)
    {
        var item = (System.Windows.Controls.MenuItem)sender;
        item.ApplyTemplate();
        if (item.Template?.FindName("PART_Popup", item) is System.Windows.Controls.Primitives.Popup popup)
            popup.PopupAnimation = System.Windows.Controls.Primitives.PopupAnimation.None;
        // The Fluent theme also slides a submenu down 90 px when it opens (a storyboard in its template).
        // The theme's transform is frozen, so the storyboard would animate a copy; give the submenu its own
        // transform and cancel the slide as soon as it starts, so the submenu just appears in place.
        if (item.Template?.FindName("SubmenuBorder", item) is UIElement border
            && border.RenderTransform is TranslateTransform && _noSlide.Add(border))
        {
            var slide = new TranslateTransform();
            border.RenderTransform = slide;
            item.SubmenuOpened += (_, e) =>
            {
                if (e.OriginalSource != item) return;
                int frames = 0;
                void Cancel(object? s, EventArgs a)
                {
                    if (slide.HasAnimatedProperties)
                    {
                        // The theme's storyboard can't be removed from here, but it can be replaced by an instant one
                        slide.BeginAnimation(TranslateTransform.YProperty, Still, System.Windows.Media.Animation.HandoffBehavior.SnapshotAndReplace);
                        CompositionTarget.Rendering -= Cancel;
                    }
                    else if (++frames >= 30) CompositionTarget.Rendering -= Cancel;
                }
                Cancel(null, EventArgs.Empty);
                CompositionTarget.Rendering += Cancel;
            };
        }
    }

    private readonly List<System.Windows.Controls.MenuItem> _widgetItems = [];

    /// <summary>One tick per thing the widget can show, under "O que mostrar".</summary>
    private void BuildWidgetMenu()
    {
        var menu = (System.Windows.Controls.MenuItem)WidgetItemsHeader.Parent;
        foreach (var (key, label) in WidgetOption.All)
        {
            var item = new System.Windows.Controls.MenuItem { Header = L.T(label), IsCheckable = true, Tag = key, StaysOpenOnClick = true };
            item.Click += (_, _) => _options!.WidgetItems.First(w => w.Key == key).IsOn = item.IsChecked;
            _widgetItems.Add(item);
            menu.Items.Add(item);
        }
    }

    private void Unit_Click(object sender, RoutedEventArgs e)
    {
        if ((string)((FrameworkElement)sender).Tag == "F") _options!.Fahrenheit = true; else _options!.Celsius = true;
    }

    private void Theme_Click(object sender, RoutedEventArgs e) =>
        _options!.Theme = _options.Themes.First(t => t.Value == (string)((FrameworkElement)sender).Tag);

    private void Language_Click(object sender, RoutedEventArgs e)
    {
        string lang = (string)((FrameworkElement)sender).Tag;
        if (lang != Settings.Current.Language) ChangeLanguage(lang);
    }

    private void Refresh_Click(object sender, RoutedEventArgs e) =>
        _options!.Interval = _options.Intervals.First(t => t.Value == (string)((FrameworkElement)sender).Tag);

    private void Usage_Click(object sender, RoutedEventArgs e) => SetUsage(UsageItem.IsChecked);

    private void SetUsage(bool on)
    {
        Settings.Current.CountUsage = on;
        Settings.Save();
        _usage.Apply();
    }

    private async void Autostart_Click(object sender, RoutedEventArgs e)
    {
        _options!.StartWithWindows = AutostartItem.IsChecked;
        if (_options.HasAutostartNote)
            await ShowDialogAsync("", L.T("Iniciar com o Windows"), _options.AutostartNote, "Ok");
    }

    private void WidgetShow_Click(object sender, RoutedEventArgs e) => _options!.WidgetOn = WidgetShowItem.IsChecked;
    private void WidgetTop_Click(object sender, RoutedEventArgs e) => _options!.WidgetOnTop = WidgetTopItem.IsChecked;

    private void HideWindow_Click(object sender, RoutedEventArgs e) => Close();
    private void Exit_Click(object sender, RoutedEventArgs e) => ExitApp();

    private static void OpenLink(string url) =>
        System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(url) { UseShellExecute = true });

    private static string VersionsPage => UsageCounter.SiteUrl + (L.English ? "/en/versions.html" : "/versoes.html");

    private void Versions_Click(object sender, RoutedEventArgs e) => OpenLink(VersionsPage);
    private void Privacy_Click(object sender, RoutedEventArgs e) => OpenLink(UsageCounter.SiteUrl + (L.English ? "/en/privacy.html" : "/privacidade.html"));
    private void GitHub_Click(object sender, RoutedEventArgs e) => OpenLink(Updater.RepoUrl);

    private async void About_Click(object sender, RoutedEventArgs e) =>
        await ShowDialogAsync("", "Sensora " + _updater.CurrentVersion,
            L.English
                ? "Hardware and temperatures of your PC on one screen. Free and open source (MIT).\n\nSensors by LibreHardwareMonitor and PawnIO. Icons: Fugue (Yusuke Kamiyamane) and Kyo-Tux."
                : "O hardware e as temperaturas do seu PC em uma tela só. Grátis e de código aberto (MIT).\n\nSensores via LibreHardwareMonitor e PawnIO. Ícones: Fugue (Yusuke Kamiyamane) e Kyo-Tux.",
            "Ok");

    private async void ChangeLanguage(string language)
    {
        bool now = await ShowDialogAsync("", language == "en" ? "Change to English?" : "Mudar para português?",
            language == "en" ? "Sensora reopens in English." : "O Sensora reabre em português.",
            language == "en" ? "Reopen now" : "Reabrir agora", language == "en" ? "Cancel" : "Cancelar");
        if (!now) return;
        Settings.Current.Language = language;
        Settings.Save();
        Restart();
    }

    private string ReportText() => Report.Build(_pages, _updater.CurrentVersion);

    private async void CopyReport_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            Clipboard.SetText(ReportText());
            await ShowDialogAsync("", L.T("Copiado"), L.T("Copiado. É só colar onde quiser."), "Ok");
        }
        catch (Exception ex)
        {
            await ShowDialogAsync("", L.T("Não deu pra copiar"), ex.Message, "Ok");
        }
    }

    private async void SaveReport_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new Microsoft.Win32.SaveFileDialog
        {
            FileName = $"Sensora {DateTime.Now:yyyy-MM-dd HH-mm}.txt",
            Filter = L.T("Texto") + " (*.txt)|*.txt",
            InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
        };
        if (dialog.ShowDialog(this) != true) return;
        try
        {
            File.WriteAllText(dialog.FileName, ReportText(), new System.Text.UTF8Encoding(true));
            await ShowDialogAsync("", L.T("Salvo"), L.T("Salvo em ") + dialog.FileName, "Ok");
        }
        catch (Exception ex)
        {
            await ShowDialogAsync("", L.T("Não deu pra salvar"), ex.Message, "Ok");
        }
    }

    protected override void OnKeyDown(System.Windows.Input.KeyEventArgs e)
    {
        var mods = System.Windows.Input.Keyboard.Modifiers;
        if (e.Key == System.Windows.Input.Key.S && mods == System.Windows.Input.ModifierKeys.Control) { SaveReport_Click(this, e); e.Handled = true; }
        else if (e.Key == System.Windows.Input.Key.C && mods == (System.Windows.Input.ModifierKeys.Control | System.Windows.Input.ModifierKeys.Shift)) { CopyReport_Click(this, e); e.Handled = true; }
        base.OnKeyDown(e);
    }

    // ---------- pages ----------

    private void UpdateCard(CategoryPage page, HardwareReading hw, List<(string Key, string Name, Reading Reading)> rows,
                            Reading headline, string caption)
    {
        HardwareCard? card = page.Cards.FirstOrDefault(c => c.Key == hw.Key);
        if (card is null)
        {
            string subtitle = hw.Type == HardwareType.Storage ? L.T(_info!.DiskDetailFor(hw.Name)) : "";
            card = new HardwareCard(hw.Key, hw.Type == HardwareType.Memory ? L.T("Memória RAM") : hw.Name.Trim(), subtitle);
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

    /// <summary>Puts the live temperature on the processor, graphics card and disk lines of the summary.</summary>
    private void UpdateSummary(string category, HardwareReading hw, Reading headline)
    {
        if (category == "battery") headline = new Reading(Battery.Now(hw), null, HeatLevel.None);
        else if (category is not ("cpu" or "gpu" or "disk")) return;   // the board probe is the socket, not the board
        SummarySection? section = _summary!.Sections.FirstOrDefault(s => s.Key == category);
        if (section is null) return;

        SummaryLine? line = category == "disk"
            ? section.Lines.FirstOrDefault(l => l.Key.Equals("disk:" + hw.Name.Trim(), StringComparison.OrdinalIgnoreCase))
              ?? section.Lines.FirstOrDefault(l => l.Key.StartsWith("disk:") && hw.Name.Contains(l.Key[5..], StringComparison.OrdinalIgnoreCase))
            : section.Lines.FirstOrDefault(l => l.Key == (category == "battery" ? "battery:" + hw.Key : category));
        if (line is null)
        {
            // A device the system info didn't list (a second graphics card, a USB disk): add it.
            line = section.Add(category == "disk" ? "disk:" + hw.Name.Trim() : category + ":" + hw.Key, hw.Name.Trim());
        }
        line.Apply(headline);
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
    private static Brush Ok => Appearance.HeatOk;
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
