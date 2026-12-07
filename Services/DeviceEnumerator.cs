using System.Management;
using DevicePulse.Models;

namespace DevicePulse.Services;

public static class DeviceEnumerator
{
    private const string LeanQuery =
        "SELECT DeviceID, Name, PNPClass, Manufacturer, Status, PNPDeviceID, Present FROM Win32_PnPEntity";

    private const string FullQuery =
        "SELECT DeviceID, Name, PNPClass, Manufacturer, Description, Status, Service, ClassGuid, PNPDeviceID, Present, HardwareID FROM Win32_PnPEntity";

    public static IReadOnlyDictionary<string, DeviceInfo> Snapshot(DeviceSnapshotMode mode = DeviceSnapshotMode.Full)
    {
        var map = new Dictionary<string, DeviceInfo>(StringComparer.OrdinalIgnoreCase);
        var query = mode == DeviceSnapshotMode.Lean ? LeanQuery : FullQuery;

        using var searcher = new ManagementObjectSearcher(query);
        searcher.Options.Rewindable = false;
        searcher.Options.ReturnImmediately = true;
        searcher.Options.Timeout = TimeSpan.FromSeconds(15);

        using var results = searcher.Get();

        foreach (ManagementObject mo in results)
        {
            using (mo)
            {
                var deviceId = mo["DeviceID"]?.ToString();
                if (string.IsNullOrWhiteSpace(deviceId))
                {
                    continue;
                }

                var present = mo["Present"] is bool b ? b : true;
                if (!present)
                {
                    continue;
                }

                var pnpId = mo["PNPDeviceID"]?.ToString() ?? deviceId;
                var (vid, pid) = UsbIdParser.TryParse(pnpId);

                string? hardwareIds = null;
                string? description = null;
                string? service = null;
                string? classGuid = null;

                if (mode == DeviceSnapshotMode.Full)
                {
                    hardwareIds = ReadHardwareIds(mo["HardwareID"]);
                    description = mo["Description"]?.ToString();
                    service = mo["Service"]?.ToString();
                    classGuid = mo["ClassGuid"]?.ToString();
                }

                map[deviceId] = new DeviceInfo
                {
                    DeviceId = deviceId,
                    Name = mo["Name"]?.ToString() ?? "Bilinmeyen cihaz",
                    PnpClass = mo["PNPClass"]?.ToString(),
                    Manufacturer = mo["Manufacturer"]?.ToString(),
                    Description = description,
                    Status = mo["Status"]?.ToString(),
                    Service = service,
                    ClassGuid = classGuid,
                    HardwareIds = hardwareIds,
                    VendorId = vid,
                    ProductId = pid,
                    IsPresent = true
                };
            }
        }

        return map;
    }

    private static string? ReadHardwareIds(object? value)
    {
        if (value is string[] arr && arr.Length > 0)
        {
            return string.Join(", ", arr.Take(3));
        }

        return value?.ToString();
    }
}
