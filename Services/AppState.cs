using DevicePulse.Models;

namespace DevicePulse.Services;

public static class AppState
{
    public static AppSettings Settings { get; set; } = SettingsStore.Load();

    public static bool LaunchedInBackground { get; set; }
}
