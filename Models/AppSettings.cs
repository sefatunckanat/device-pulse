namespace DevicePulse.Models;

public sealed class AppSettings
{
    public bool StartWithWindows { get; set; }
    public bool MinimizeToTray { get; set; } = true;
    public bool CloseToTray { get; set; } = true;
    public bool StartMinimizedToTray { get; set; }
    public bool NotifyWatchedEvents { get; set; } = true;
    public bool OnlyWatchedDevices { get; set; }
}
