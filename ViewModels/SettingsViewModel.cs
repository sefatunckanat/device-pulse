using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using DevicePulse.Models;
using DevicePulse.Services;

namespace DevicePulse.ViewModels;

public partial class SettingsViewModel : ObservableObject
{
    private readonly Action? _onSaved;

    [ObservableProperty]
    private bool _startWithWindows;

    [ObservableProperty]
    private bool _minimizeToTray = true;

    [ObservableProperty]
    private bool _closeToTray = true;

    [ObservableProperty]
    private bool _startMinimizedToTray;

    [ObservableProperty]
    private bool _notifyWatchedEvents = true;

    [ObservableProperty]
    private bool _onlyWatchedDevices;

    [ObservableProperty]
    private string _statusMessage = string.Empty;

    public SettingsViewModel(AppSettings settings, Action? onSaved = null)
    {
        _onSaved = onSaved;
        StartWithWindows = settings.StartWithWindows || StartupRegistration.IsEnabled();
        MinimizeToTray = settings.MinimizeToTray;
        CloseToTray = settings.CloseToTray;
        StartMinimizedToTray = settings.StartMinimizedToTray;
        NotifyWatchedEvents = settings.NotifyWatchedEvents;
        OnlyWatchedDevices = settings.OnlyWatchedDevices;
    }

    partial void OnStartWithWindowsChanged(bool value)
    {
        if (value)
        {
            StartMinimizedToTray = true;
        }
    }

    [RelayCommand]
    private void Save()
    {
        var settings = new AppSettings
        {
            StartWithWindows = StartWithWindows,
            MinimizeToTray = MinimizeToTray,
            CloseToTray = CloseToTray,
            StartMinimizedToTray = StartMinimizedToTray,
            NotifyWatchedEvents = NotifyWatchedEvents,
            OnlyWatchedDevices = OnlyWatchedDevices
        };

        try
        {
            StartupRegistration.Apply(StartWithWindows);
            SettingsStore.Save(settings);
            AppState.Settings = settings;
            StatusMessage = "Ayarlar kaydedildi.";
            _onSaved?.Invoke();
        }
        catch (Exception ex)
        {
            StatusMessage = $"Kaydedilemedi: {ex.Message}";
        }
    }
}
