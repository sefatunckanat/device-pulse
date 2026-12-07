using System.Threading;
using System.Windows;
using DevicePulse.Services;

namespace DevicePulse;

public partial class App : System.Windows.Application
{
    private Mutex? _mutex;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        _mutex = new Mutex(true, @"Local\DevicePulse.SingleInstance", out var createdNew);
        if (!createdNew)
        {
            System.Windows.MessageBox.Show(
                "Device Pulse zaten çalışıyor. Sistem tepsisinden açabilirsin.",
                "Device Pulse",
                MessageBoxButton.OK,
                MessageBoxImage.Information);
            Shutdown();
            return;
        }

        AppState.Settings = SettingsStore.Load();
        AppState.Settings.StartWithWindows = StartupRegistration.IsEnabled();
        AppState.LaunchedInBackground = e.Args.Any(a =>
            string.Equals(a, "--background", StringComparison.OrdinalIgnoreCase));

        ShutdownMode = ShutdownMode.OnExplicitShutdown;

        var main = new MainWindow();
        MainWindow = main;

        var startInTray = AppState.LaunchedInBackground || AppState.Settings.StartMinimizedToTray;
        if (startInTray)
        {
            main.ShowInTaskbar = false;
            main.WindowState = WindowState.Minimized;
        }

        main.Show();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        try
        {
            _mutex?.ReleaseMutex();
        }
        catch
        {
            // ignore abandoned mutex races
        }

        _mutex?.Dispose();
        base.OnExit(e);
    }
}
