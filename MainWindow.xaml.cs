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

    public MainWindow()
    {
        InitializeComponent();

        var monitor = new DeviceMonitorService();
        _viewModel = new MainViewModel(monitor);
        DataContext = _viewModel;

        _viewModel.PropertyChanged += OnViewModelPropertyChanged;

        Loaded += OnLoaded;
        Closed += OnClosed;
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        ApplyInventoryVisibility(_viewModel.IsInventoryVisible);
        _nativeListener.DeviceChange += OnNativeDeviceChange;
        _nativeListener.Attach(this);
        _viewModel.Start();
    }

    private void OnNativeDeviceChange(object? sender, string source) =>
        _viewModel.NotifyOsDeviceChange(source);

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
        if (e.OriginalSource is Button)
        {
            return;
        }

        if (sender is FrameworkElement { DataContext: WatchedDevice watch })
        {
            _viewModel.FocusWatchedCommand.Execute(watch);
        }
    }

    private void OnClosed(object? sender, EventArgs e)
    {
        _viewModel.PropertyChanged -= OnViewModelPropertyChanged;
        _nativeListener.DeviceChange -= OnNativeDeviceChange;
        _nativeListener.Dispose();
        _viewModel.Dispose();
    }
}
