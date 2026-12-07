using System.Windows;
using DevicePulse.ViewModels;

namespace DevicePulse;

public partial class WatchedDevicesWindow : Window
{
    private readonly MainViewModel _viewModel;

    public WatchedDevicesWindow(MainViewModel viewModel)
    {
        InitializeComponent();
        _viewModel = viewModel;
        DataContext = viewModel;
    }

    private void DisplayName_LostFocus(object sender, RoutedEventArgs e) =>
        _viewModel.PersistWatches();

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        _viewModel.PersistWatches();
        System.Windows.MessageBox.Show(
            this,
            "İzlenen cihazlar kaydedildi.",
            "Device Pulse",
            MessageBoxButton.OK,
            MessageBoxImage.Information);
    }

    private void Close_Click(object sender, RoutedEventArgs e) => Close();
}
