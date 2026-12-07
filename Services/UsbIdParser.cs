using System.Text.RegularExpressions;

namespace DevicePulse.Services;

public static partial class UsbIdParser
{
    [GeneratedRegex(@"VID_([0-9A-Fa-f]{4})", RegexOptions.IgnoreCase)]
    private static partial Regex VidRegex();

    [GeneratedRegex(@"PID_([0-9A-Fa-f]{4})", RegexOptions.IgnoreCase)]
    private static partial Regex PidRegex();

    public static (string? Vid, string? Pid) TryParse(string? pnpDeviceId)
    {
        if (string.IsNullOrWhiteSpace(pnpDeviceId))
        {
            return (null, null);
        }

        var vid = VidRegex().Match(pnpDeviceId);
        var pid = PidRegex().Match(pnpDeviceId);
        return (
            vid.Success ? vid.Groups[1].Value.ToUpperInvariant() : null,
            pid.Success ? pid.Groups[1].Value.ToUpperInvariant() : null);
    }
}
