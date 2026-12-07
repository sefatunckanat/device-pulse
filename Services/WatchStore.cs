using System.IO;
using System.Text.Json;
using DevicePulse.Models;

namespace DevicePulse.Services;

public static class WatchStore
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true
    };

    private static readonly string WatchesPath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "DevicePulse",
        "watches.json");

    public static IReadOnlyList<WatchedDeviceRecord> Load()
    {
        try
        {
            if (!File.Exists(WatchesPath))
            {
                return [];
            }

            var json = File.ReadAllText(WatchesPath);
            return JsonSerializer.Deserialize<List<WatchedDeviceRecord>>(json, JsonOptions) ?? [];
        }
        catch
        {
            return [];
        }
    }

    public static void Save(IEnumerable<WatchedDevice> watches)
    {
        var dir = Path.GetDirectoryName(WatchesPath);
        if (!string.IsNullOrWhiteSpace(dir))
        {
            Directory.CreateDirectory(dir);
        }

        var records = watches.Select(w => new WatchedDeviceRecord
        {
            DeviceId = w.DeviceId,
            OriginalName = w.OriginalName,
            DisplayName = w.DisplayName,
            VendorId = w.VendorId,
            ProductId = w.ProductId,
            PnpClass = w.PnpClass,
            MatchKey = w.MatchKey
        }).ToList();

        var json = JsonSerializer.Serialize(records, JsonOptions);
        File.WriteAllText(WatchesPath, json);
    }
}
