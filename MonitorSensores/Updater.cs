using System.Reflection;
using Velopack;
using Velopack.Sources;

namespace MonitorSensores;

public enum UpdateState { Hidden, Available, Downloading, Ready }

/// <summary>
/// Discord-style updates: check quietly, show a button when there is a new version,
/// download only when the user clicks it, then ask before restarting.
/// Velopack downloads just the changed files (delta packages) when it can.
/// </summary>
public sealed class Updater : Observable
{
    /// <summary>Where releases are published (GitHub Releases of this repository).</summary>
    public const string RepoUrl = "https://github.com/geosegat/sensora";

    private readonly UpdateManager _manager;
    private UpdateInfo? _pending;

    public Updater()
    {
        // SENSORA_UPDATE_SOURCE lets a local folder of releases stand in for GitHub, for testing.
        string? local = Environment.GetEnvironmentVariable("SENSORA_UPDATE_SOURCE");
        _manager = string.IsNullOrWhiteSpace(local)
            ? new UpdateManager(new GithubSource(RepoUrl, null, false))
            : new UpdateManager(local);
    }

    public string CurrentVersion =>
        _manager.CurrentVersion?.ToString()
        ?? Assembly.GetExecutingAssembly().GetName().Version?.ToString(3)
        ?? "";

    private UpdateState _state = UpdateState.Hidden;
    public UpdateState State { get => _state; private set { if (Set(ref _state, value)) Notify(nameof(ButtonText)); } }

    private int _progress;
    public int Progress { get => _progress; private set { if (Set(ref _progress, value)) Notify(nameof(ButtonText)); } }

    public string NewVersion => _pending?.TargetFullRelease.Version.ToString() ?? "";

    public string ButtonText => L.T(State switch
    {
        UpdateState.Available => $"Baixar atualização {NewVersion}",
        UpdateState.Downloading => $"Baixando… {Progress}%",
        UpdateState.Ready => "Reiniciar para atualizar",
        _ => "",
    });

    /// <summary>Silent check; does nothing when the app wasn't installed by the Sensora installer (e.g. running from Visual Studio).</summary>
    public async Task CheckAsync()
    {
        if (!_manager.IsInstalled || State is UpdateState.Downloading or UpdateState.Ready) return;
        try
        {
            _pending = await _manager.CheckForUpdatesAsync();
            Notify(nameof(NewVersion));
            State = _pending is null ? UpdateState.Hidden : UpdateState.Available;
        }
        catch (Exception)
        {
            // Offline or GitHub unreachable: try again on the next check.
        }
    }

    private bool _checking;
    public bool IsChecking { get => _checking; private set { if (Set(ref _checking, value)) Notify(nameof(CheckText)); } }

    private string _checkResult = "";
    /// <summary>Answer to the last manual check, shown under the version number.</summary>
    public string CheckResult { get => _checkResult; private set => Set(ref _checkResult, value); }

    public string CheckText => L.T(IsChecking ? "Procurando…" : "Procurar atualizações");

    /// <summary>The "Procurar atualizações" link: checks right away and says what it found.</summary>
    public async Task CheckNowAsync()
    {
        if (IsChecking || State is UpdateState.Downloading or UpdateState.Ready) return;
        if (!_manager.IsInstalled)
        {
            CheckResult = L.T("Só funciona no Sensora instalado.");
            return;
        }

        IsChecking = true;
        CheckResult = "";
        try
        {
            _pending = await _manager.CheckForUpdatesAsync();
            Notify(nameof(NewVersion));
            State = _pending is null ? UpdateState.Hidden : UpdateState.Available;
            CheckResult = _pending is null ? L.T("Você já tem a versão mais recente.") : "";
        }
        catch (Exception)
        {
            CheckResult = L.T("Não deu pra procurar. Confira a internet.");
        }
        finally
        {
            IsChecking = false;
        }
    }

    /// <summary>The button: download when an update is available, restart when it is ready.</summary>
    public async Task<bool> DownloadAsync()
    {
        if (_pending is null || State != UpdateState.Available) return false;
        State = UpdateState.Downloading;
        Progress = 0;
        try
        {
            await _manager.DownloadUpdatesAsync(_pending, p => System.Windows.Application.Current.Dispatcher.Invoke(() => Progress = p));
            State = UpdateState.Ready;
            return true;
        }
        catch (Exception)
        {
            State = UpdateState.Available; // let the user try again
            throw;
        }
    }

    /// <summary>
    /// Closes the app and lets the updater swap the files quietly (no Velopack progress window),
    /// then reopens Sensora, which shows its own loading screen.
    /// </summary>
    public void RestartNow()
    {
        if (_pending is null || State != UpdateState.Ready) return;
        _manager.WaitExitThenApplyUpdates(_pending, silent: true, restart: true);
        State = UpdateState.Hidden; // so ApplyOnExit doesn't queue it a second time
        System.Windows.Application.Current.Shutdown();
    }

    /// <summary>If the user said "later", install quietly when the app closes, without reopening it.</summary>
    public void ApplyOnExit()
    {
        if (_pending is not null && State == UpdateState.Ready)
            _manager.WaitExitThenApplyUpdates(_pending, silent: true, restart: false);
    }
}
