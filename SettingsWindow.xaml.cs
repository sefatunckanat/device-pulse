using System.Windows;
using DevicePulse.Services;
using DevicePulse.ViewModels;

namespace DevicePulse;

public partial class SettingsWindow : Window
{
    public SettingsWindow()
    {
        InitializeComponent();
        DataContext = new SettingsViewModel(AppState.Settings, onSaved: () => { });
    }

    private void Close_Click(object sender, RoutedEventArgs e) => Close();
}
