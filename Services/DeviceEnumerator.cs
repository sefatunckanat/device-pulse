using System.Management;
using DevicePulse.Models;

namespace DevicePulse.Services;

public static class DeviceEnumerator
{
    private const string Query =
        "SELECT DeviceID, Name, PNPClass, Manufacturer, Description, Status, Service, ClassGuid, PNPDeviceID, Present, HardwareID FROM Win32_PnPEntity";

    public static IReadOnlyDictionary<string, DeviceInfo> Snapshot()
    {
        var map = new Dictionary<string, DeviceInfo>(StringComparer.OrdinalIgnoreCase);

        using var searcher = new ManagementObjectSearcher(Query);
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
                var hardwareIds = ReadHardwareIds(mo["HardwareID"]);

                map[deviceId] = new DeviceInfo
                {
                    DeviceId = deviceId,
                    Name = mo["Name"]?.ToString() ?? "Bilinmeyen cihaz",
                    PnpClass = mo["PNPClass"]?.ToString(),
                    Manufacturer = mo["Manufacturer"]?.ToString(),
                    Description = mo["Description"]?.ToString(),
                    Status = mo["Status"]?.ToString(),
                    Service = mo["Service"]?.ToString(),
                    ClassGuid = mo["ClassGuid"]?.ToString(),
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
