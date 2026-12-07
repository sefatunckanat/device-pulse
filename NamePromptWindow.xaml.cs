using System.Windows;
using System.Windows.Input;

namespace DevicePulse;

public partial class NamePromptWindow : Window
{
    public string ResultName { get; private set; } = string.Empty;

    public NamePromptWindow(string titleHint, string initialName)
    {
        InitializeComponent();
        HintText.Text = titleHint;
        NameBox.Text = initialName;
        NameBox.SelectAll();
        Loaded += (_, _) => NameBox.Focus();
    }

    private void Save_Click(object sender, RoutedEventArgs e) => Accept();

    private void Cancel_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
        Close();
    }

    private void NameBox_KeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            Accept();
        }
        else if (e.Key == Key.Escape)
        {
            DialogResult = false;
            Close();
        }
    }

    private void Accept()
    {
        ResultName = NameBox.Text.Trim();
        if (string.IsNullOrWhiteSpace(ResultName))
        {
            System.Windows.MessageBox.Show(
                this,
                "Bir isim girmen gerekiyor.",
                "Device Pulse",
                MessageBoxButton.OK,
                MessageBoxImage.Information);
            return;
        }

        DialogResult = true;
        Close();
    }
}
