namespace DevicePulse.Models;

public sealed class DeviceInfo : IEquatable<DeviceInfo>
{
    public required string DeviceId { get; init; }
    public string Name { get; init; } = "Bilinmeyen cihaz";
    public string? PnpClass { get; init; }
    public string? Manufacturer { get; init; }
    public string? Description { get; init; }
    public string? Status { get; init; }
    public string? Service { get; init; }
    public string? ClassGuid { get; init; }
    public string? HardwareIds { get; init; }
    public string? VendorId { get; init; }
    public string? ProductId { get; init; }
    public bool IsPresent { get; init; } = true;

    public string ClassDisplay =>
        string.IsNullOrWhiteSpace(PnpClass) ? "Diğer" : PnpClass;

    public string ShortId
    {
        get
        {
            var id = DeviceId;
            if (id.Length <= 48)
            {
                return id;
            }

            return id[..24] + "…" + id[^16..];
        }
    }

    public bool Equals(DeviceInfo? other) =>
        other is not null &&
        string.Equals(DeviceId, other.DeviceId, StringComparison.OrdinalIgnoreCase);

    public override bool Equals(object? obj) => obj is DeviceInfo other && Equals(other);

    public override int GetHashCode() =>
        StringComparer.OrdinalIgnoreCase.GetHashCode(DeviceId);
}
