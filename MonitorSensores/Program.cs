using System.ComponentModel;
using System.Diagnostics;
using System.Security.AccessControl;
using System.Security.Principal;
using Velopack;

namespace MonitorSensores;

public static class Program
{
    /// <summary>Started by Windows at sign-in (Options → Start with Windows): no opening screen, straight to the tray.</summary>
    public const string TrayArgument = "--tray";

    // One Sensora at a time: a second launch asks the first to show its window, then quits.
    private const string InstanceName = @"Local\Sensora.Instance";
    private const string ShowEventName = @"Local\Sensora.Show";

    [STAThread]
    public static void Main(string[] args)
    {
        // Must run first: Velopack uses it to handle install / update / uninstall hooks and then exits early.
        VelopackApp.Build().Run();

        Settings.Load();
        L.Init(Settings.Current.Language);
        bool toTray = args.Contains(TrayArgument);

        if (TryShowRunningInstance()) return;

        // CPU and board sensors need administrator rights. The exe itself doesn't demand them (so the installer
        // and updater can run it quietly); instead it relaunches elevated here. If the user says no, it opens
        // anyway with fewer sensors.
        if (!IsAdministrator() && TryRelaunchElevated(args))
            return;

        using var instance = new Mutex(true, InstanceName, out bool first);
        if (!first) return;
        using EventWaitHandle showSignal = CreateShowSignal();

        // Drawn by the processor instead of the graphics card: the screens are simple and change once a second,
        // and this keeps the graphics driver (about 20 MB) out of the Sensora, and the graphics card free for games.
        System.Windows.Media.RenderOptions.ProcessRenderMode = System.Windows.Interop.RenderMode.SoftwareOnly;
        var app = new App();
        app.InitializeComponent();
        Appearance.ApplyTheme(Settings.Current.Theme);
        // Show unexpected errors instead of closing without a word.
        app.DispatcherUnhandledException += (_, e) =>
        {
            System.Windows.MessageBox.Show(L.T($"Algo deu errado no Sensora:\n\n{e.Exception.Message}"), "Sensora",
                System.Windows.MessageBoxButton.OK, System.Windows.MessageBoxImage.Error);
            e.Handled = true;
        };
        // Opening screen first, on its own; the main window appears once the sensors are read.
        app.Startup += async (_, _) =>
        {
            var main = new MainWindow();
            app.MainWindow = main;
            app.ShutdownMode = System.Windows.ShutdownMode.OnExplicitShutdown;   // the window hides to the tray; Exit ends the app
            ListenForShowRequests(showSignal, main);

            if (toTray)
            {
                await main.LoadAsync();
                return;
            }

            var splash = new SplashWindow();
            splash.Show();
            // SENSORA_LOADING_DEMO=1 holds the opening screen a few seconds, to look at it.
            if (Environment.GetEnvironmentVariable("SENSORA_LOADING_DEMO") == "1") await Task.Delay(6000);
            await main.LoadAsync();
            await splash.FinishAsync();   // the S leaves first, so the two never show together
            main.Show();
            main.Activate();
        };
        app.Run();
    }

    /// <summary>If Sensora is already open (maybe hidden in the tray), bring its window up and say so.</summary>
    private static bool TryShowRunningInstance()
    {
        try
        {
            if (!EventWaitHandle.TryOpenExisting(ShowEventName, out EventWaitHandle? signal)) return false;
            using (signal) signal.Set();
            return true;
        }
        catch (UnauthorizedAccessException)
        {
            return false;
        }
    }

    /// <summary>The event a second launch sets. Open to the signed-in user, so a non-elevated launch can reach the elevated app.</summary>
    private static EventWaitHandle CreateShowSignal()
    {
        var security = new EventWaitHandleSecurity();
        security.AddAccessRule(new EventWaitHandleAccessRule(WindowsIdentity.GetCurrent().User!,
            EventWaitHandleRights.Synchronize | EventWaitHandleRights.Modify, AccessControlType.Allow));
        security.AddAccessRule(new EventWaitHandleAccessRule(new SecurityIdentifier(WellKnownSidType.InteractiveSid, null),
            EventWaitHandleRights.Synchronize | EventWaitHandleRights.Modify, AccessControlType.Allow));
        return EventWaitHandleAcl.Create(false, EventResetMode.AutoReset, ShowEventName, out _, security);
    }

    private static void ListenForShowRequests(EventWaitHandle signal, MainWindow main)
    {
        var thread = new Thread(() =>
        {
            while (true)
            {
                try { signal.WaitOne(); }
                catch (ObjectDisposedException) { return; }
                main.Dispatcher.BeginInvoke(main.ShowFromTray);
            }
        }) { IsBackground = true, Name = "Sensora show requests" };
        thread.Start();
    }

    private static bool IsAdministrator()
    {
        using var identity = WindowsIdentity.GetCurrent();
        return new WindowsPrincipal(identity).IsInRole(WindowsBuiltInRole.Administrator);
    }

    private static bool TryRelaunchElevated(string[] args)
    {
        if (Environment.GetEnvironmentVariable("SENSORA_NO_ELEVATE") == "1") return false;
        try
        {
            var start = new ProcessStartInfo(Environment.ProcessPath!)
            {
                UseShellExecute = true,
                Verb = "runas",
                WorkingDirectory = AppContext.BaseDirectory,
            };
            foreach (string a in args) start.ArgumentList.Add(a);
            Process.Start(start);
            return true;
        }
        catch (Win32Exception)
        {
            return false; // the user clicked "No" on the Windows prompt
        }
    }
}
