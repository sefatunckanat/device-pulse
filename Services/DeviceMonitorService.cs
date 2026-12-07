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
    private bool _uiActive = true;
    private string _pendingSource = "startup";

    public event EventHandler<DeviceChangeRecord>? ChangeDetected;
    public event EventHandler<IReadOnlyList<DeviceInfo>>? DevicesRefreshed;
    public event EventHandler<string>? StatusChanged;

    public DeviceMonitorService()
    {
        _sync = SynchronizationContext.Current;
    }

    public bool IsUiActive
    {
        get
        {
            lock (_gate)
            {
                return _uiActive;
            }
        }
        set
        {
            bool becameActive;
            lock (_gate)
            {
                becameActive = value && !_uiActive;
                _uiActive = value;
            }

            if (becameActive)
            {
                // Pencere açılınca tam envanter + ayrıntı alanları.
                ScheduleRefresh("ui-activate", immediate: true, forceFull: true);
            }
        }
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

        var mode = IsUiActive ? DeviceSnapshotMode.Full : DeviceSnapshotMode.Lean;
        _snapshot = DeviceEnumerator.Snapshot(mode).ToDictionary(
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
            // WMI yedek kanal: bazı PnP değişimleri WM_DEVICECHANGE üretmez.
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

    public void NotifyOsDeviceChange(string source) => ScheduleRefresh(source);

    public void RefreshNow(string source = "manual") =>
        ScheduleRefresh(source, immediate: true, forceFull: IsUiActive);

    private void OnWmiEvent(object sender, EventArrivedEventArgs e)
    {
        var eventType = Convert.ToInt32(e.NewEvent["EventType"] ?? 0);
        var source = eventType switch
        {
            2 => "wmi-arrival",
            3 => "wmi-removal",
            _ => "wmi"
        };

        // Native WM_DEVICECHANGE zaten planlandıysa WMI'yi aynı turda birleştir.
        ScheduleRefresh(source);
    }

    private void ScheduleRefresh(string source, bool immediate = false, bool forceFull = false)
    {
        CancellationToken token;
        var delayMs = immediate ? 0 : 420;

        lock (_gate)
        {
            // Aynı burst içinde gelen ikinci kaynak (WMI+native) mevcut debounce'u uzatır, ekstra tarama açmaz.
            _pendingSource = MergeSource(_pendingSource, source);

            _debounceCts?.Cancel();
            _debounceCts?.Dispose();
            _debounceCts = new CancellationTokenSource();
            token = _debounceCts.Token;

            if (!immediate && source.StartsWith("wmi", StringComparison.OrdinalIgnoreCase))
            {
                // Native genelde biraz önce gelir; WMI için kısa ekstra bekleme birleştirmeyi güçlendirir.
                delayMs = 520;
            }
        }

        var useFull = forceFull;
        _ = Task.Run(async () =>
        {
            try
            {
                if (delayMs > 0)
                {
                    await Task.Delay(delayMs, token);
                }

                DiffAndPublish(_pendingSource, useFull || IsUiActive);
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

    private static string MergeSource(string current, string incoming)
    {
        if (string.IsNullOrWhiteSpace(current) || current == "startup")
        {
            return incoming;
        }

        if (current == incoming)
        {
            return current;
        }

        var hasWin = current.StartsWith("win", StringComparison.OrdinalIgnoreCase) ||
                     incoming.StartsWith("win", StringComparison.OrdinalIgnoreCase);
        var hasWmi = current.StartsWith("wmi", StringComparison.OrdinalIgnoreCase) ||
                     incoming.StartsWith("wmi", StringComparison.OrdinalIgnoreCase);

        if (hasWin && hasWmi)
        {
            return "win+wmi";
        }

        return incoming;
    }

    private void DiffAndPublish(string source, bool fullSnapshot)
    {
        var mode = fullSnapshot ? DeviceSnapshotMode.Full : DeviceSnapshotMode.Lean;
        var next = DeviceEnumerator.Snapshot(mode).ToDictionary(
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
                .OrderBy(d => d.Name, StringComparer.CurrentCultureIgnoreCase)
                .ToList();

            removed = _snapshot.Values
                .Where(d => !next.ContainsKey(d.DeviceId))
                .OrderBy(d => d.Name, StringComparer.CurrentCultureIgnoreCase)
                .ToList();

            changed = next.Values
                .Where(d => _snapshot.TryGetValue(d.DeviceId, out var old) &&
                            !string.Equals(old.Status, d.Status, StringComparison.OrdinalIgnoreCase))
                .Select(d => (_snapshot[d.DeviceId], d))
                .ToList();

            // Lean tarama sonrası full alanları koru (aynı DeviceId için).
            if (mode == DeviceSnapshotMode.Lean)
            {
                foreach (var (id, device) in next.ToList())
                {
                    if (_snapshot.TryGetValue(id, out var previous) &&
                        previous.Description is not null)
                    {
                        next[id] = new DeviceInfo
                        {
                            DeviceId = device.DeviceId,
                            Name = device.Name,
                            PnpClass = device.PnpClass,
                            Manufacturer = device.Manufacturer,
                            Description = previous.Description,
                            Status = device.Status,
                            Service = previous.Service,
                            ClassGuid = previous.ClassGuid,
                            HardwareIds = previous.HardwareIds,
                            VendorId = device.VendorId,
                            ProductId = device.ProductId,
                            IsPresent = true
                        };
                    }
                }
            }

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
        RaiseStatus($"Canlı izleme açık · {next.Count} cihaz · son: {DateTime.Now:HH:mm:ss}");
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
