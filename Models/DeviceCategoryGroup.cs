using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;

namespace DevicePulse.Models;

public partial class DeviceCategoryGroup : ObservableObject
{
    public required string Name { get; init; }

    public ObservableCollection<DeviceInfo> Devices { get; } = [];

    [ObservableProperty]
    private bool _isExpanded = true;

    [ObservableProperty]
    private int _count;

    public string Header => $"{Name} ({Count})";
}
