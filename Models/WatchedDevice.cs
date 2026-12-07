using CommunityToolkit.Mvvm.ComponentModel;

namespace DevicePulse.Models;

public partial class WatchedDevice : ObservableObject
{
    public required string DeviceId { get; init; }
    public required string OriginalName { get; init; }
    public string? VendorId { get; init; }
    public string? ProductId { get; init; }
    public string? PnpClass { get; init; }
    public string? MatchKey { get; init; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ChipLabel))]
    [NotifyPropertyChangedFor(nameof(ShortLabel))]
    private string _displayName = string.Empty;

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
                return $"{DisplayName} ({VendorId}:{ProductId})";
            }

            return DisplayName;
        }
    }

    public string ShortLabel
    {
        get
        {
            var label = string.IsNullOrWhiteSpace(DisplayName) ? OriginalName : DisplayName;
            return label.Length <= 28 ? label : label[..26] + "…";
        }
    }

    public static WatchedDevice FromRecord(WatchedDeviceRecord record) =>
        new()
        {
            DeviceId = record.DeviceId,
            OriginalName = string.IsNullOrWhiteSpace(record.OriginalName)
                ? record.DisplayName
                : record.OriginalName,
            DisplayName = string.IsNullOrWhiteSpace(record.DisplayName)
                ? record.OriginalName
                : record.DisplayName,
            VendorId = record.VendorId,
            ProductId = record.ProductId,
            PnpClass = record.PnpClass,
            MatchKey = record.MatchKey
        };
}
