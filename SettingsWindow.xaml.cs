using System.Windows;
using DevicePulse.Models;
using DevicePulse.Services;
using DevicePulse.ViewModels;

namespace DevicePulse;

public partial class SettingsWindow : Window
{
    public SettingsWindow(Action<AppSettings>? onSaved = null)
    {
        InitializeComponent();
        DataContext = new SettingsViewModel(AppState.Settings, () =>
        {
            onSaved?.Invoke(AppState.Settings);
        });
    }

    private void Close_Click(object sender, RoutedEventArgs e) => Close();
}
