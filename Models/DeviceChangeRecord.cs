using CommunityToolkit.Mvvm.ComponentModel;

namespace DevicePulse.Models;

public partial class DeviceChangeRecord : ObservableObject
{
    public required Guid Id { get; init; }
    public required DateTime Timestamp { get; init; }
    public required DeviceEventKind Kind { get; init; }
    public required string Title { get; init; }
    public string? Detail { get; init; }
    public DeviceInfo? Device { get; init; }
    public string? TriggerSource { get; init; }

    [ObservableProperty]
    private bool _isWatchedMatch;

    [ObservableProperty]
    private bool _isHighlighted;

    public string KindLabel => Kind switch
    {
        DeviceEventKind.Connected => "TAKILDI",
        DeviceEventKind.Disconnected => "ÇIKARILDI",
        DeviceEventKind.Changed => "DEĞİŞTİ",
        _ => "SİSTEM"
    };

    public string TimeLabel => Timestamp.ToString("HH:mm:ss.fff");
}
