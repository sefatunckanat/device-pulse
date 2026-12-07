using System.Management;
using DevicePulse.Models;

namespace DevicePulse.Services;

public sealed class DeviceMonitorService : IDisposable
{
    private readonly object _gate = new();
    private readonly SynchronizationContext? _sync;
    private ManagementEventWatcher? _watcher;
    private Dictionary<string, DeviceInfo> _snapshot = new(StringComparer.OrdinalIgnoreCase);
    private CancellationTokenSource? _debounceCts;
    private bool _started;

    public event EventHandler<DeviceChangeRecord>? ChangeDetected;
    public event EventHandler<IReadOnlyList<DeviceInfo>>? DevicesRefreshed;
    public event EventHandler<string>? StatusChanged;

    public DeviceMonitorService()
    {
        _sync = SynchronizationContext.Current;
    }

    public IReadOnlyList<DeviceInfo> CurrentDevices
    {
        get
        {
            lock (_gate)
            {
                return _snapshot.Values
                    .OrderBy(d => d.ClassDisplay)
                    .ThenBy(d => d.Name)
                    .ToList();
            }
        }
    }

    public void Start()
    {
        if (_started)
        {
            return;
        }

        _started = true;
        RaiseStatus("Cihaz envanteri taranıyor…");

        _snapshot = DeviceEnumerator.Snapshot().ToDictionary(
            kv => kv.Key,
            kv => kv.Value,
            StringComparer.OrdinalIgnoreCase);

        RaiseDevices();
        Raise(
            DeviceEventKind.System,
            "İzleme başladı",
            $"{_snapshot.Count} cihaz bulundu. Tak/çıkar olayları dinleniyor.",
            null,
            "startup");

        try
        {
            var query = new WqlEventQuery(
                "SELECT * FROM Win32_DeviceChangeEvent WHERE EventType = 2 OR EventType = 3");
            _watcher = new ManagementEventWatcher(query);
            _watcher.EventArrived += OnWmiEvent;
            _watcher.Start();
            RaiseStatus($"Canlı izleme açık · {_snapshot.Count} cihaz");
        }
        catch (Exception ex)
        {
            RaiseStatus($"WMI izleyici başlatılamadı: {ex.Message}");
            Raise(
                DeviceEventKind.System,
                "WMI hatası",
                ex.Message,
                null,
                "wmi");
        }
    }

    public void NotifyOsDeviceChange(string source)
    {
        ScheduleRefresh(source);
    }

    public void RefreshNow(string source = "manual")
    {
        ScheduleRefresh(source, immediate: true);
    }

    private void OnWmiEvent(object sender, EventArrivedEventArgs e)
    {
        var eventType = Convert.ToInt32(e.NewEvent["EventType"] ?? 0);
        var source = eventType switch
        {
            2 => "wmi-arrival",
            3 => "wmi-removal",
            _ => "wmi"
        };

        ScheduleRefresh(source);
    }

    private void ScheduleRefresh(string source, bool immediate = false)
    {
        CancellationToken token;
        lock (_gate)
        {
            _debounceCts?.Cancel();
            _debounceCts?.Dispose();
            _debounceCts = new CancellationTokenSource();
            token = _debounceCts.Token;
        }

        _ = Task.Run(async () =>
        {
            try
            {
                if (!immediate)
                {
                    await Task.Delay(350, token);
                }

                DiffAndPublish(source);
            }
            catch (OperationCanceledException)
            {
                // Newer device change superseded this refresh.
            }
            catch (Exception ex)
            {
                Raise(
                    DeviceEventKind.System,
                    "Tarama hatası",
                    ex.Message,
                    null,
                    source);
            }
        }, token);
    }

    private void DiffAndPublish(string source)
    {
        var next = DeviceEnumerator.Snapshot().ToDictionary(
            kv => kv.Key,
            kv => kv.Value,
            StringComparer.OrdinalIgnoreCase);

        List<DeviceInfo> added;
        List<DeviceInfo> removed;
        List<(DeviceInfo Before, DeviceInfo After)> changed;

        lock (_gate)
        {
            added = next.Values
                .Where(d => !_snapshot.ContainsKey(d.DeviceId))
                .OrderBy(d => d.Name)
                .ToList();

            removed = _snapshot.Values
                .Where(d => !next.ContainsKey(d.DeviceId))
                .OrderBy(d => d.Name)
                .ToList();

            changed = next.Values
                .Where(d => _snapshot.TryGetValue(d.DeviceId, out var old) &&
                            !string.Equals(old.Status, d.Status, StringComparison.OrdinalIgnoreCase))
                .Select(d => (_snapshot[d.DeviceId], d))
                .ToList();

            _snapshot = next;
        }

        foreach (var device in added)
        {
            Raise(
                DeviceEventKind.Connected,
                device.Name,
                BuildDetail(device, "Sisteme eklendi"),
                device,
                source);
        }

        foreach (var device in removed)
        {
            Raise(
                DeviceEventKind.Disconnected,
                device.Name,
                BuildDetail(device, "Sistemden kaldırıldı"),
                device,
                source);
        }

        foreach (var (before, after) in changed)
        {
            Raise(
                DeviceEventKind.Changed,
                after.Name,
                $"Durum: {before.Status ?? "?"} → {after.Status ?? "?"}",
                after,
                source);
        }

        RaiseDevices();
        RaiseStatus($"Canlı izleme açık · {_snapshot.Count} cihaz · son: {DateTime.Now:HH:mm:ss}");
    }

    private static string BuildDetail(DeviceInfo device, string action)
    {
        var parts = new List<string> { action };

        if (!string.IsNullOrWhiteSpace(device.PnpClass))
        {
            parts.Add($"Sınıf: {device.PnpClass}");
        }

        if (!string.IsNullOrWhiteSpace(device.Manufacturer))
        {
            parts.Add($"Üretici: {device.Manufacturer}");
        }

        if (!string.IsNullOrWhiteSpace(device.VendorId) || !string.IsNullOrWhiteSpace(device.ProductId))
        {
            parts.Add($"VID/PID: {device.VendorId ?? "????"}:{device.ProductId ?? "????"}");
        }

        parts.Add($"ID: {device.DeviceId}");
        return string.Join(" · ", parts);
    }

    private void Raise(
        DeviceEventKind kind,
        string title,
        string? detail,
        DeviceInfo? device,
        string? source)
    {
        var record = new DeviceChangeRecord
        {
            Id = Guid.NewGuid(),
            Timestamp = DateTime.Now,
            Kind = kind,
            Title = title,
            Detail = detail,
            Device = device,
            TriggerSource = source
        };

        Post(() => ChangeDetected?.Invoke(this, record));
    }

    private void RaiseDevices()
    {
        var list = CurrentDevices;
        Post(() => DevicesRefreshed?.Invoke(this, list));
    }

    private void RaiseStatus(string status) =>
        Post(() => StatusChanged?.Invoke(this, status));

    private void Post(Action action)
    {
        if (_sync is null)
        {
            action();
            return;
        }

        _sync.Post(_ => action(), null);
    }

    public void Dispose()
    {
        lock (_gate)
        {
            _debounceCts?.Cancel();
            _debounceCts?.Dispose();
            _debounceCts = null;
        }

        if (_watcher is not null)
        {
            _watcher.EventArrived -= OnWmiEvent;
            try
            {
                _watcher.Stop();
            }
            catch
            {
                // ignore shutdown races
            }

            _watcher.Dispose();
            _watcher = null;
        }
    }
}
