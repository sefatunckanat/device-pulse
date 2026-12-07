using CommunityToolkit.Mvvm.ComponentModel;

namespace DevicePulse.Models;

public partial class WatchedDevice : ObservableObject
{
    public required string DeviceId { get; init; }
    public required string Name { get; init; }
    public string? VendorId { get; init; }
    public string? ProductId { get; init; }
    public string? PnpClass { get; init; }
    public string? MatchKey { get; init; }

    [ObservableProperty]
    private bool _isOnline;

    [ObservableProperty]
    private bool _isFlashing;

    public string ChipLabel
    {
        get
        {
            if (!string.IsNullOrWhiteSpace(VendorId) && !string.IsNullOrWhiteSpace(ProductId))
            {
                return $"{Name} ({VendorId}:{ProductId})";
            }

            return Name;
        }
    }

    public string ShortLabel =>
        Name.Length <= 28 ? Name : Name[..26] + "…";
}
