namespace DevicePulse.Models;

public sealed class WatchedDeviceRecord
{
    public string DeviceId { get; set; } = string.Empty;
    public string OriginalName { get; set; } = string.Empty;
    public string DisplayName { get; set; } = string.Empty;
    public string? VendorId { get; set; }
    public string? ProductId { get; set; }
    public string? PnpClass { get; set; }
    public string? MatchKey { get; set; }
}
