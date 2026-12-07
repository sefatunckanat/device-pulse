using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using DevicePulse.Models;
using DevicePulse.Services;
using DevicePulse.ViewModels;

namespace DevicePulse;

public partial class MainWindow : Window
{
    private readonly MainViewModel _viewModel;
    private readonly NativeDeviceListener _nativeListener = new();
    private readonly GridLength _inventoryWidth = new(0.95, GridUnitType.Star);
    private readonly GridLength _gapWidth = new(14);
    private TrayService? _tray;
    private SettingsWindow? _settingsWindow;
    private WatchedDevicesWindow? _watchedWindow;
    private bool _trayTipShown;
    private bool _suppressStateHandler;

    public MainWindow()
    {
        InitializeComponent();

        var monitor = new DeviceMonitorService();
        _viewModel = new MainViewModel(monitor);
        _viewModel.PromptForWatchName = PromptForWatchName;
        DataContext = _viewModel;

        _viewModel.PropertyChanged += OnViewModelPropertyChanged;
        _viewModel.WatchedEventRaised += OnWatchedEventRaised;

        Loaded += OnLoaded;
        IsVisibleChanged += OnIsVisibleChanged;
        StateChanged += OnStateChanged;
        Closing += OnClosing;
        Closed += OnClosed;
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        _tray ??= new TrayService(this);
        _tray.OpenSettingsRequested -= OnTrayOpenSettings;
        _tray.OpenSettingsRequested += OnTrayOpenSettings;
        _tray.OpenWatchedRequested -= OnTrayOpenWatched;
        _tray.OpenWatchedRequested += OnTrayOpenWatched;

        ApplyInventoryVisibility(_viewModel.IsInventoryVisible);
        _nativeListener.DeviceChange += OnNativeDeviceChange;
        _nativeListener.Attach(this);
        _viewModel.Start();

        if (AppState.LaunchedInBackground || AppState.Settings.StartMinimizedToTray)
        {
            HideToTray(showTip: false);
        }
        else
        {
            _viewModel.SetUiActive(true);
        }
    }

    private void OnIsVisibleChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (IsVisible && WindowState != WindowState.Minimized)
        {
            _viewModel.SetUiActive(true);
        }
        else if (!IsVisible)
        {
            _viewModel.SetUiActive(false);
        }
    }

    private void OnTrayOpenSettings(object? sender, EventArgs e) => OpenSettings();

    private void OnTrayOpenWatched(object? sender, EventArgs e) => OpenWatchedDevices();

    private void OnNativeDeviceChange(object? sender, string source) =>
        _viewModel.NotifyOsDeviceChange(source);

    private void OnWatchedEventRaised(object? sender, DeviceChangeRecord e)
    {
        var label = _viewModel.WatchedDevices
            .FirstOrDefault(w => DeviceWatchMatcher.Matches(w, e.Device))
            ?.DisplayName ?? e.Title;
        _tray?.NotifyWatched(e, AppState.Settings, label);
    }

    private string? PromptForWatchName(string originalName, string suggestedName)
    {
        var dialog = new NamePromptWindow(
            $"Sistem adı: {originalName}",
            suggestedName)
        {
            Owner = IsVisible ? this : null
        };

        return dialog.ShowDialog() == true ? dialog.ResultName : null;
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(MainViewModel.IsInventoryVisible))
        {
            ApplyInventoryVisibility(_viewModel.IsInventoryVisible);
        }

        if (e.PropertyName == nameof(MainViewModel.SelectedEvent) &&
            _viewModel.SelectedEvent is not null)
        {
            Dispatcher.BeginInvoke(() =>
            {
                EventsList.ScrollIntoView(_viewModel.SelectedEvent);
            }, System.Windows.Threading.DispatcherPriority.Background);
        }
    }

    private void OnStateChanged(object? sender, EventArgs e)
    {
        if (_suppressStateHandler || _tray is null)
        {
            return;
        }

        if (WindowState == WindowState.Minimized && AppState.Settings.MinimizeToTray)
        {
            HideToTray(showTip: !_trayTipShown);
            _trayTipShown = true;
        }
    }

    private void OnClosing(object? sender, CancelEventArgs e)
    {
        if (_tray?.ExitRequested == true)
        {
            return;
        }

        if (AppState.Settings.CloseToTray)
        {
            e.Cancel = true;
            HideToTray(showTip: !_trayTipShown);
            _trayTipShown = true;
        }
    }

    private void HideToTray(bool showTip)
    {
        if (_tray is null)
        {
            return;
        }

        _suppressStateHandler = true;
        try
        {
            _viewModel.SetUiActive(false);
            _tray.HideToTray(showTip);
            WindowState = WindowState.Normal;
        }
        finally
        {
            _suppressStateHandler = false;
        }
    }

    private void ApplyInventoryVisibility(bool visible)
    {
        if (visible)
        {
            InventoryColumn.Width = _inventoryWidth;
            InventoryGap.Width = _gapWidth;
            EventsColumn.Width = new GridLength(1.2, GridUnitType.Star);
            DetailColumn.Width = new GridLength(0.85, GridUnitType.Star);
            return;
        }

        InventoryColumn.Width = new GridLength(0);
        InventoryGap.Width = new GridLength(0);
        EventsColumn.Width = new GridLength(1.2, GridUnitType.Star);
        DetailColumn.Width = new GridLength(1.2, GridUnitType.Star);
    }

    private void DeviceItem_Click(object sender, MouseButtonEventArgs e)
    {
        if (sender is FrameworkElement { DataContext: DeviceInfo device })
        {
            _viewModel.SelectedDevice = device;
        }
    }

    private void WatchedChip_Click(object sender, MouseButtonEventArgs e)
    {
        if (e.OriginalSource is System.Windows.Controls.Button)
        {
            return;
        }

        if (sender is FrameworkElement { DataContext: WatchedDevice watch })
        {
            _viewModel.FocusWatchedCommand.Execute(watch);
        }
    }

    private void OpenSettings_Click(object sender, RoutedEventArgs e) => OpenSettings();

    private void OpenWatched_Click(object sender, RoutedEventArgs e) => OpenWatchedDevices();

    private void OpenSettings()
    {
        if (_settingsWindow is { IsVisible: true })
        {
            _settingsWindow.Activate();
            return;
        }

        _settingsWindow = new SettingsWindow(settings =>
        {
            _viewModel.ApplyOnlyWatchedFromSettings(settings.OnlyWatchedDevices);
        })
        {
            Owner = IsVisible ? this : null
        };
        _settingsWindow.Closed += (_, _) => _settingsWindow = null;
        _settingsWindow.Show();
    }

    private void OpenWatchedDevices()
    {
        if (_watchedWindow is { IsVisible: true })
        {
            _watchedWindow.Activate();
            return;
        }

        _watchedWindow = new WatchedDevicesWindow(_viewModel)
        {
            Owner = IsVisible ? this : null
        };
        _watchedWindow.Closed += (_, _) =>
        {
            _viewModel.PersistWatches();
            _watchedWindow = null;
        };
        _watchedWindow.Show();
    }

    private void OnClosed(object? sender, EventArgs e)
    {
        _viewModel.PersistWatches();
        _viewModel.PropertyChanged -= OnViewModelPropertyChanged;
        _viewModel.WatchedEventRaised -= OnWatchedEventRaised;
        if (_tray is not null)
        {
            _tray.OpenSettingsRequested -= OnTrayOpenSettings;
            _tray.OpenWatchedRequested -= OnTrayOpenWatched;
        }

        _nativeListener.DeviceChange -= OnNativeDeviceChange;
        _nativeListener.Dispose();
        _tray?.Dispose();
        _viewModel.Dispose();
        System.Windows.Application.Current.Shutdown();
    }
}
