using System.ComponentModel;
using System.Diagnostics;
using System.Security.Principal;
using Velopack;

namespace MonitorSensores;

public static class Program
{
    [STAThread]
    public static void Main(string[] args)
    {
        // Must run first: Velopack uses it to handle install / update / uninstall hooks and then exits early.
        VelopackApp.Build().Run();

        // CPU and board sensors need administrator rights. The exe itself doesn't demand them (so the installer
        // and updater can run it quietly); instead it relaunches elevated here. If the user says no, it opens
        // anyway with fewer sensors.
        if (!IsAdministrator() && TryRelaunchElevated(args))
            return;

        var app = new App();
        app.InitializeComponent();
        // Show unexpected errors instead of closing without a word.
        app.DispatcherUnhandledException += (_, e) =>
        {
            System.Windows.MessageBox.Show($"Algo deu errado no Sensora:\n\n{e.Exception.Message}", "Sensora",
                System.Windows.MessageBoxButton.OK, System.Windows.MessageBoxImage.Error);
            e.Handled = true;
        };
        // Opening screen first, on its own; the main window appears once the sensors are read.
        app.Startup += async (_, _) =>
        {
            var splash = new SplashWindow();
            splash.Show();
            var main = new MainWindow();
            app.MainWindow = main;
            app.ShutdownMode = System.Windows.ShutdownMode.OnMainWindowClose;   // closing the opening screen must not end the app
            // SENSORA_LOADING_DEMO=1 holds the opening screen a few seconds, to look at it.
            if (Environment.GetEnvironmentVariable("SENSORA_LOADING_DEMO") == "1") await Task.Delay(6000);
            await main.LoadAsync();
            await splash.FinishAsync();   // the S leaves first, so the two never show together
            main.Show();
            main.Activate();
        };
        app.Run();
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
