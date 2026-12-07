using System.Collections.ObjectModel;
using System.Windows.Data;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using DevicePulse.Models;
using DevicePulse.Services;

namespace DevicePulse.ViewModels;

public partial class MainViewModel : ObservableObject, IDisposable
{
    private readonly DeviceMonitorService _monitor;
    private readonly object _eventsLock = new();
    private readonly object _devicesLock = new();
    private readonly Dictionary<string, bool> _expandedState = new(StringComparer.OrdinalIgnoreCase);
    private readonly DispatcherTimer _flashTimer;
    private List<DeviceInfo> _allDevices = [];
    private bool _uiActive = true;
    private bool _eventsViewDirty;
    private bool _inventoryDirty;

    public ObservableCollection<DeviceChangeRecord> Events { get; } = [];
    public ObservableCollection<DeviceCategoryGroup> DeviceCategories { get; } = [];
    public ObservableCollection<WatchedDevice> WatchedDevices { get; } = [];
    public ListCollectionView EventsView { get; }

    [ObservableProperty]
    private string _statusText = "Hazırlanıyor…";

    [ObservableProperty]
    private string _searchText = string.Empty;

    [ObservableProperty]
    private bool _onlyUsb;

    [ObservableProperty]
    private bool _onlyInteresting = true;

    [ObservableProperty]
    private bool _onlyWatchedDevices;

    [ObservableProperty]
    private bool _isInventoryVisible = true;

    [ObservableProperty]
    private DeviceChangeRecord? _selectedEvent;

    [ObservableProperty]
    private DeviceInfo? _selectedDevice;

    [ObservableProperty]
    private int _connectedCount;

    [ObservableProperty]
    private int _disconnectedCount;

    [ObservableProperty]
    private string _detailTitle = "Bir olay veya cihaz seç";

    [ObservableProperty]
    private string _detailBody = "USB / PnP tak-çıkar olayları burada ayrıntılı görünecek.";

    [ObservableProperty]
    private string _inventoryToggleLabel = "Envanteri gizle";

    [ObservableProperty]
    private bool _hasWatchedDevices;

    public event EventHandler<DeviceChangeRecord>? WatchedEventRaised;

    /// <summary>
    /// UI prompts for a custom watch name. Return null to cancel.
    /// args: (originalDeviceName, suggestedDisplayName)
    /// </summary>
    public Func<string, string, string?>? PromptForWatchName { get; set; }

    public MainViewModel(DeviceMonitorService monitor)
    {
        _monitor = monitor;
        BindingOperations.EnableCollectionSynchronization(Events, _eventsLock);

        EventsView = (ListCollectionView)CollectionViewSource.GetDefaultView(Events);
        EventsView.Filter = FilterEvent;

        _flashTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(220) };
        _flashTimer.Tick += OnFlashTick;

        _monitor.ChangeDetected += OnChangeDetected;
        _monitor.DevicesRefreshed += OnDevicesRefreshed;
        _monitor.StatusChanged += OnStatusChanged;

        OnlyWatchedDevices = AppState.Settings.OnlyWatchedDevices;
        LoadPersistedWatches();
    }

    public void Start() => _monitor.Start();

    public void NotifyOsDeviceChange(string source) => _monitor.NotifyOsDeviceChange(source);

    /// <summary>
    /// Pencere görünürken tam UI güncelle; tepsideyken sadece veri/izleme güncelle.
    /// </summary>
    public void SetUiActive(bool active)
    {
        if (_uiActive == active)
        {
            return;
        }

        _uiActive = active;
        _monitor.IsUiActive = active;

        if (!active)
        {
            return;
        }

        if (_inventoryDirty)
        {
            RebuildCategories();
            _inventoryDirty = false;
        }

        if (_eventsViewDirty)
        {
            EventsView.Refresh();
            _eventsViewDirty = false;
        }
    }

    partial void OnSearchTextChanged(string value)
    {
        RebuildCategories();
        EventsView.Refresh();
    }

    partial void OnOnlyUsbChanged(bool value)
    {
        RebuildCategories();
        EventsView.Refresh();
    }

    partial void OnOnlyInterestingChanged(bool value) => EventsView.Refresh();

    partial void OnOnlyWatchedDevicesChanged(bool value)
    {
        AppState.Settings.OnlyWatchedDevices = value;
        SettingsStore.Save(AppState.Settings);
        EventsView.Refresh();
        StatusText = value
            ? "Mod: sadece takip edilen cihazlar"
            : "Mod: tüm cihaz olayları";
    }

    partial void OnIsInventoryVisibleChanged(bool value) =>
        InventoryToggleLabel = value ? "Envanteri gizle" : "Envanteri göster";

    public void ApplyOnlyWatchedFromSettings(bool value)
    {
        if (OnlyWatchedDevices == value)
        {
            EventsView.Refresh();
            return;
        }

        OnlyWatchedDevices = value;
    }

    partial void OnSelectedEventChanged(DeviceChangeRecord? value)
    {
        if (value is null)
        {
            return;
        }

        if (value.Device is not null)
        {
            SelectedDevice = value.Device;
        }

        DetailTitle = value.IsWatchedMatch
            ? $"★ İZLENEN · {value.KindLabel} · {value.Title}"
            : $"{value.KindLabel} · {value.Title}";
        DetailBody = BuildEventDetail(value);
    }

    partial void OnSelectedDeviceChanged(DeviceInfo? value)
    {
        if (value is null)
        {
            return;
        }

        DetailTitle = IsDeviceWatched(value) ? $"★ İzleniyor · {value.Name}" : value.Name;
        DetailBody = BuildDeviceDetail(value);
    }

    private void OnChangeDetected(object? sender, DeviceChangeRecord e)
    {
        e.IsWatchedMatch = DeviceWatchMatcher.MatchesAny(WatchedDevices, e.Device);

        if (e.Device is not null)
        {
            UpdateWatchOnlineState(e.Device, e.Kind == DeviceEventKind.Connected);
        }

        // Sadece takip modunda: izlenmeyen tak/çıkar/değişim ve sistem gürültüsünü günlüğe yazma.
        if (OnlyWatchedDevices && !e.IsWatchedMatch)
        {
            return;
        }

        lock (_eventsLock)
        {
            Events.Insert(0, e);
            while (Events.Count > 500)
            {
                Events.RemoveAt(Events.Count - 1);
            }
        }

        if (e.Kind == DeviceEventKind.Connected)
        {
            ConnectedCount++;
        }
        else if (e.Kind == DeviceEventKind.Disconnected)
        {
            DisconnectedCount++;
        }

        if (e.IsWatchedMatch && e.Kind is DeviceEventKind.Connected or DeviceEventKind.Disconnected)
        {
            e.IsHighlighted = true;
            SelectedEvent = e;
            if (_uiActive)
            {
                StartFlash(e.Device);
            }

            var watchName = FindWatchDisplayName(e.Device) ?? e.Title;
            StatusText = $"İzlenen cihaz {e.KindLabel.ToLowerInvariant()}: {watchName}";
            WatchedEventRaised?.Invoke(this, e);
        }
        else if (_uiActive &&
                 !OnlyWatchedDevices &&
                 e.Kind is DeviceEventKind.Connected or DeviceEventKind.Disconnected &&
                 SelectedEvent?.IsWatchedMatch != true)
        {
            SelectedEvent = e;
        }

        if (_uiActive)
        {
            EventsView.Refresh();
        }
        else
        {
            _eventsViewDirty = true;
        }
    }

    private void OnDevicesRefreshed(object? sender, IReadOnlyList<DeviceInfo> devices)
    {
        lock (_devicesLock)
        {
            _allDevices = devices as List<DeviceInfo> ?? devices.ToList();
        }

        foreach (var watch in WatchedDevices)
        {
            watch.IsOnline = _allDevices.Any(d => DeviceWatchMatcher.Matches(watch, d));
        }

        if (_uiActive)
        {
            RebuildCategories();
            _inventoryDirty = false;
        }
        else
        {
            _inventoryDirty = true;
        }
    }

    private void OnStatusChanged(object? sender, string status) => StatusText = status;

    private void RebuildCategories()
    {
        foreach (var group in DeviceCategories)
        {
            _expandedState[group.Name] = group.IsExpanded;
        }

        var filtered = _allDevices.Where(FilterDevicePredicate).ToList();
        var grouped = filtered
            .GroupBy(d => d.ClassDisplay)
            .OrderBy(g => g.Key)
            .ToList();

        DeviceCategories.Clear();
        foreach (var group in grouped)
        {
            var category = new DeviceCategoryGroup
            {
                Name = group.Key,
                IsExpanded = _expandedState.TryGetValue(group.Key, out var expanded) ? expanded : true,
                Count = group.Count()
            };

            foreach (var device in group.OrderBy(d => d.Name))
            {
                category.Devices.Add(device);
            }

            DeviceCategories.Add(category);
        }
    }

    private bool FilterDevicePredicate(DeviceInfo device)
    {
        if (OnlyUsb && !IsUsbRelated(device))
        {
            return false;
        }

        if (string.IsNullOrWhiteSpace(SearchText))
        {
            return true;
        }

        return Contains(device.Name, SearchText) ||
               Contains(device.Manufacturer, SearchText) ||
               Contains(device.PnpClass, SearchText) ||
               Contains(device.DeviceId, SearchText) ||
               Contains(device.VendorId, SearchText) ||
               Contains(device.ProductId, SearchText);
    }

    private bool FilterEvent(object obj)
    {
        if (obj is not DeviceChangeRecord record)
        {
            return false;
        }

        if (OnlyWatchedDevices && !record.IsWatchedMatch)
        {
            return false;
        }

        if (OnlyInteresting && record.Kind == DeviceEventKind.System)
        {
            return false;
        }

        if (OnlyUsb && record.Device is not null && !IsUsbRelated(record.Device))
        {
            return false;
        }

        if (string.IsNullOrWhiteSpace(SearchText))
        {
            return true;
        }

        return Contains(record.Title, SearchText) ||
               Contains(record.Detail, SearchText) ||
               (record.Device is not null && FilterDevicePredicate(record.Device));
    }

    public bool IsDeviceWatched(DeviceInfo? device) =>
        device is not null && DeviceWatchMatcher.MatchesAny(WatchedDevices, device);

    private void UpdateWatchOnlineState(DeviceInfo device, bool online)
    {
        foreach (var watch in WatchedDevices.Where(w => DeviceWatchMatcher.Matches(w, device)))
        {
            watch.IsOnline = online;
        }
    }

    private void StartFlash(DeviceInfo? device)
    {
        if (device is null)
        {
            return;
        }

        foreach (var watch in WatchedDevices)
        {
            watch.IsFlashing = DeviceWatchMatcher.Matches(watch, device);
        }

        _flashTimer.Stop();
        _flashTicksLeft = 8;
        _flashTimer.Start();
    }

    private int _flashTicksLeft;

    private void OnFlashTick(object? sender, EventArgs e)
    {
        _flashTicksLeft--;
        if (_flashTicksLeft > 0)
        {
            foreach (var watch in WatchedDevices.Where(w => w.IsFlashing || w.IsOnline))
            {
                if (_flashTicksLeft % 2 == 0 && WatchedDevices.Any(w => w.IsFlashing))
                {
                    // keep flashing flag; visual toggles via style trigger if needed
                }
            }

            return;
        }

        _flashTimer.Stop();
        foreach (var watch in WatchedDevices)
        {
            watch.IsFlashing = false;
        }

        foreach (var evt in Events.Where(x => x.IsHighlighted).Take(20).ToList())
        {
            // keep highlight border, only stop chip flash
        }
    }

    private static bool IsUsbRelated(DeviceInfo device)
    {
        if (!string.IsNullOrWhiteSpace(device.VendorId) || !string.IsNullOrWhiteSpace(device.ProductId))
        {
            return true;
        }

        return Contains(device.DeviceId, "USB") ||
               Contains(device.PnpClass, "USB") ||
               Contains(device.Service, "usb");
    }

    private static bool Contains(string? haystack, string needle) =>
        !string.IsNullOrWhiteSpace(haystack) &&
        haystack.Contains(needle, StringComparison.OrdinalIgnoreCase);

    private static string BuildEventDetail(DeviceChangeRecord record)
    {
        var lines = new List<string>
        {
            $"Zaman: {record.Timestamp:yyyy-MM-dd HH:mm:ss.fff}",
            $"Olay: {record.KindLabel}",
            $"İzlenen eşleşme: {(record.IsWatchedMatch ? "Evet" : "Hayır")}",
            $"Kaynak: {record.TriggerSource ?? "-"}"
        };

        if (!string.IsNullOrWhiteSpace(record.Detail))
        {
            lines.Add(record.Detail);
        }

        if (record.Device is not null)
        {
            lines.Add(string.Empty);
            lines.Add(BuildDeviceDetail(record.Device));
        }

        return string.Join(Environment.NewLine, lines);
    }

    private static string BuildDeviceDetail(DeviceInfo device) =>
        string.Join(Environment.NewLine, new[]
        {
            $"Ad: {device.Name}",
            $"Sınıf: {device.ClassDisplay}",
            $"Üretici: {device.Manufacturer ?? "-"}",
            $"Durum: {device.Status ?? "-"}",
            $"Servis: {device.Service ?? "-"}",
            $"VID: {device.VendorId ?? "-"}",
            $"PID: {device.ProductId ?? "-"}",
            $"Hardware ID: {device.HardwareIds ?? "-"}",
            $"Device ID: {device.DeviceId}",
            $"Class GUID: {device.ClassGuid ?? "-"}"
        });

    [RelayCommand]
    private void Refresh() => _monitor.RefreshNow("manual");

    [RelayCommand]
    private void ClearEvents()
    {
        lock (_eventsLock)
        {
            Events.Clear();
        }

        ConnectedCount = 0;
        DisconnectedCount = 0;
        SelectedEvent = null;
        DetailTitle = "Günlük temizlendi";
        DetailBody = "Yeni tak/çıkar olayları burada görünecek.";
    }

    [RelayCommand]
    private void ToggleInventory() => IsInventoryVisible = !IsInventoryVisible;

    [RelayCommand]
    private void ExpandAllCategories()
    {
        foreach (var category in DeviceCategories)
        {
            category.IsExpanded = true;
            _expandedState[category.Name] = true;
        }
    }

    [RelayCommand]
    private void CollapseAllCategories()
    {
        foreach (var category in DeviceCategories)
        {
            category.IsExpanded = false;
            _expandedState[category.Name] = false;
        }
    }

    private void LoadPersistedWatches()
    {
        foreach (var record in WatchStore.Load())
        {
            if (string.IsNullOrWhiteSpace(record.DeviceId))
            {
                continue;
            }

            WatchedDevices.Add(WatchedDevice.FromRecord(record));
        }

        HasWatchedDevices = WatchedDevices.Count > 0;
        if (HasWatchedDevices)
        {
            StatusText = $"{WatchedDevices.Count} kayıtlı izleme yüklendi.";
        }
    }

    public void PersistWatches()
    {
        foreach (var watch in WatchedDevices)
        {
            if (string.IsNullOrWhiteSpace(watch.DisplayName))
            {
                watch.DisplayName = watch.OriginalName;
            }
        }

        WatchStore.Save(WatchedDevices);
        HasWatchedDevices = WatchedDevices.Count > 0;
    }

    private string? FindWatchDisplayName(DeviceInfo? device)
    {
        if (device is null)
        {
            return null;
        }

        return WatchedDevices.FirstOrDefault(w => DeviceWatchMatcher.Matches(w, device))?.DisplayName;
    }

    [RelayCommand]
    private void WatchDevice(DeviceInfo? device)
    {
        if (device is null || IsDeviceWatched(device))
        {
            return;
        }

        var displayName = PromptForWatchName?.Invoke(device.Name, device.Name);
        if (displayName is null)
        {
            return;
        }

        if (string.IsNullOrWhiteSpace(displayName))
        {
            displayName = device.Name;
        }

        var watch = new WatchedDevice
        {
            DeviceId = device.DeviceId,
            OriginalName = device.Name,
            DisplayName = displayName.Trim(),
            VendorId = device.VendorId,
            ProductId = device.ProductId,
            PnpClass = device.PnpClass,
            MatchKey = DeviceWatchMatcher.BuildMatchKey(device),
            IsOnline = true
        };

        WatchedDevices.Add(watch);
        PersistWatches();
        StatusText = $"İzleniyor: {watch.DisplayName}";
        SelectedDevice = device;
        DetailTitle = $"★ İzleniyor · {watch.DisplayName}";
        DetailBody = BuildDeviceDetail(device) + Environment.NewLine + Environment.NewLine +
                     $"Özel ad: {watch.DisplayName}" + Environment.NewLine +
                     "Bu cihaz (veya aynı port/eşleşme) girip çıkınca olay günlüğünde vurgulanacak.";
    }

    [RelayCommand]
    private void WatchFromEvent(DeviceChangeRecord? record)
    {
        if (record?.Device is null)
        {
            return;
        }

        WatchDevice(record.Device);
    }

    [RelayCommand]
    private void UnwatchDevice(DeviceInfo? device)
    {
        if (device is null)
        {
            return;
        }

        var targets = WatchedDevices.Where(w => DeviceWatchMatcher.Matches(w, device)).ToList();
        foreach (var target in targets)
        {
            WatchedDevices.Remove(target);
        }

        if (targets.Count > 0)
        {
            PersistWatches();
            StatusText = $"İzleme bırakıldı: {device.Name}";
        }
    }

    [RelayCommand]
    private void UnwatchFromEvent(DeviceChangeRecord? record)
    {
        if (record?.Device is null)
        {
            return;
        }

        UnwatchDevice(record.Device);
    }

    [RelayCommand]
    private void UnwatchWatched(WatchedDevice? watch)
    {
        if (watch is null)
        {
            return;
        }

        WatchedDevices.Remove(watch);
        PersistWatches();
        StatusText = $"İzleme bırakıldı: {watch.DisplayName}";
    }

    [RelayCommand]
    private void FocusWatched(WatchedDevice? watch)
    {
        if (watch is null)
        {
            return;
        }

        var match = Events.FirstOrDefault(e => DeviceWatchMatcher.Matches(watch, e.Device));
        if (match is not null)
        {
            match.IsHighlighted = true;
            SelectedEvent = match;
            return;
        }

        var device = _allDevices.FirstOrDefault(d => DeviceWatchMatcher.Matches(watch, d));
        if (device is not null)
        {
            SelectedDevice = device;
            EnsureCategoryExpanded(device.ClassDisplay);
        }
    }

    private void EnsureCategoryExpanded(string className)
    {
        var category = DeviceCategories.FirstOrDefault(c =>
            string.Equals(c.Name, className, StringComparison.OrdinalIgnoreCase));
        if (category is not null)
        {
            category.IsExpanded = true;
        }
    }

    public void Dispose()
    {
        _flashTimer.Stop();
        _flashTimer.Tick -= OnFlashTick;
        _monitor.ChangeDetected -= OnChangeDetected;
        _monitor.DevicesRefreshed -= OnDevicesRefreshed;
        _monitor.StatusChanged -= OnStatusChanged;
        _monitor.Dispose();
    }
}
