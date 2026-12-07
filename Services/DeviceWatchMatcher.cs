using DevicePulse.Models;

namespace DevicePulse.Services;

public static class DeviceWatchMatcher
{
    public static string BuildMatchKey(DeviceInfo device)
    {
        var id = NormalizeId(device.DeviceId);
        var portTail = ExtractPortTail(id);
        var vid = device.VendorId ?? string.Empty;
        var pid = device.ProductId ?? string.Empty;
        return $"{vid}|{pid}|{portTail}".ToUpperInvariant();
    }

    public static bool Matches(WatchedDevice watch, DeviceInfo? device)
    {
        if (device is null)
        {
            return false;
        }

        if (string.Equals(watch.DeviceId, device.DeviceId, StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        var watchKey = watch.MatchKey;
        if (!string.IsNullOrWhiteSpace(watchKey) &&
            string.Equals(watchKey, BuildMatchKey(device), StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        var left = NormalizeId(watch.DeviceId);
        var right = NormalizeId(device.DeviceId);

        if (left.Length >= 12 && right.Contains(left, StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        if (right.Length >= 12 && left.Contains(right, StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        if (!string.IsNullOrWhiteSpace(watch.VendorId) &&
            !string.IsNullOrWhiteSpace(watch.ProductId) &&
            string.Equals(watch.VendorId, device.VendorId, StringComparison.OrdinalIgnoreCase) &&
            string.Equals(watch.ProductId, device.ProductId, StringComparison.OrdinalIgnoreCase))
        {
            var leftTail = ExtractPortTail(left);
            var rightTail = ExtractPortTail(right);
            if (!string.IsNullOrWhiteSpace(leftTail) &&
                string.Equals(leftTail, rightTail, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    public static bool MatchesAny(IEnumerable<WatchedDevice> watches, DeviceInfo? device) =>
        device is not null && watches.Any(w => Matches(w, device));

    private static string NormalizeId(string? id) =>
        (id ?? string.Empty).Replace('\\', '/').Trim();

    private static string ExtractPortTail(string normalizedId)
    {
        if (string.IsNullOrWhiteSpace(normalizedId))
        {
            return string.Empty;
        }

        var parts = normalizedId.Split('/', StringSplitOptions.RemoveEmptyEntries);
        return parts.Length == 0 ? normalizedId : parts[^1];
    }
}
