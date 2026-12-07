using System.Windows;
using DevicePulse.Models;
using Application = System.Windows.Application;
using Forms = System.Windows.Forms;

namespace DevicePulse.Services;

public sealed class TrayService : IDisposable
{
    private readonly Forms.NotifyIcon _notifyIcon;
    private readonly Window _window;
    private bool _exitRequested;

    public TrayService(Window window)
    {
        _window = window;
        _notifyIcon = new Forms.NotifyIcon
        {
            Icon = TrayIconFactory.Create(),
            Text = "Device Pulse",
            Visible = true
        };

        var menu = new Forms.ContextMenuStrip();
        menu.Items.Add("Göster", null, (_, _) => ShowMainWindow());
        menu.Items.Add("İzlenenler", null, (_, _) => OpenWatchedRequested?.Invoke(this, EventArgs.Empty));
        menu.Items.Add("Ayarlar", null, (_, _) => OpenSettingsRequested?.Invoke(this, EventArgs.Empty));
        menu.Items.Add(new Forms.ToolStripSeparator());
        menu.Items.Add("Çıkış", null, (_, _) => Exit());
        _notifyIcon.ContextMenuStrip = menu;
        _notifyIcon.DoubleClick += (_, _) => ShowMainWindow();
    }

    public event EventHandler? OpenSettingsRequested;
    public event EventHandler? OpenWatchedRequested;

    public bool ExitRequested => _exitRequested;

    public void ShowBalloon(string title, string text, Forms.ToolTipIcon icon = Forms.ToolTipIcon.Info)
    {
        try
        {
            _notifyIcon.BalloonTipTitle = title;
            _notifyIcon.BalloonTipText = text;
            _notifyIcon.BalloonTipIcon = icon;
            _notifyIcon.ShowBalloonTip(3500);
        }
        catch
        {
            // Balloon tips can fail on locked sessions; ignore.
        }
    }

    public void HideToTray(bool showTip = false)
    {
        _window.ShowInTaskbar = false;
        _window.Hide();
        _notifyIcon.Visible = true;

        if (showTip)
        {
            ShowBalloon("Device Pulse", "Arka planda çalışıyor. Çift tıkla geri aç.");
        }
    }

    public void ShowMainWindow()
    {
        Application.Current.Dispatcher.Invoke(() =>
        {
            _window.ShowInTaskbar = true;
            _window.Show();
            if (_window.WindowState == WindowState.Minimized)
            {
                _window.WindowState = WindowState.Normal;
            }

            _window.Activate();
            _window.Topmost = true;
            _window.Topmost = false;
            _window.Focus();
        });
    }

    public void Exit()
    {
        _exitRequested = true;
        Application.Current.Dispatcher.Invoke(() =>
        {
            Application.Current.Shutdown();
        });
    }

    public void NotifyWatched(DeviceChangeRecord record, AppSettings settings, string? displayName = null)
    {
        if (!settings.NotifyWatchedEvents || !record.IsWatchedMatch)
        {
            return;
        }

        if (record.Kind is not (DeviceEventKind.Connected or DeviceEventKind.Disconnected))
        {
            return;
        }

        if (_window.IsVisible && _window.WindowState != WindowState.Minimized)
        {
            return;
        }

        var icon = record.Kind == DeviceEventKind.Connected
            ? Forms.ToolTipIcon.Info
            : Forms.ToolTipIcon.Warning;

        ShowBalloon(record.KindLabel, displayName ?? record.Title, icon);
    }

    public void Dispose()
    {
        _notifyIcon.Visible = false;
        _notifyIcon.Dispose();
    }
}
