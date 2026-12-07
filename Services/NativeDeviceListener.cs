using System.Windows;
using System.Windows.Interop;

namespace DevicePulse.Services;

/// <summary>
/// WM_DEVICECHANGE dinleyicisi — WMI'dan daha hızlı USB/volume bildirimleri için.
/// </summary>
public sealed class NativeDeviceListener : IDisposable
{
    private const int WmDeviceChange = 0x0219;
    private const int DbtDeviceArrival = 0x8000;
    private const int DbtDeviceRemoveComplete = 0x8004;
    private const int DbtDevNodesChanged = 0x0007;

    private HwndSource? _source;
    private bool _hooked;

    public event EventHandler<string>? DeviceChange;

    public void Attach(Window window)
    {
        if (_hooked)
        {
            return;
        }

        var helper = new WindowInteropHelper(window);
        if (helper.Handle == IntPtr.Zero)
        {
            window.SourceInitialized += OnSourceInitialized;
            return;
        }

        Hook(helper.Handle);
    }

    private void OnSourceInitialized(object? sender, EventArgs e)
    {
        if (sender is not Window window)
        {
            return;
        }

        window.SourceInitialized -= OnSourceInitialized;
        var handle = new WindowInteropHelper(window).Handle;
        Hook(handle);
    }

    private void Hook(IntPtr hwnd)
    {
        _source = HwndSource.FromHwnd(hwnd);
        _source?.AddHook(WndProc);
        _hooked = true;
    }

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg != WmDeviceChange)
        {
            return IntPtr.Zero;
        }

        var eventType = wParam.ToInt32();
        var source = eventType switch
        {
            DbtDeviceArrival => "win-arrival",
            DbtDeviceRemoveComplete => "win-removal",
            DbtDevNodesChanged => "win-devnodes",
            _ => $"win-{eventType:X}"
        };

        DeviceChange?.Invoke(this, source);
        return IntPtr.Zero;
    }

    public void Dispose()
    {
        if (_source is not null)
        {
            _source.RemoveHook(WndProc);
            _source = null;
        }

        _hooked = false;
    }
}
