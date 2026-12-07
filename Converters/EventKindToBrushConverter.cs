using System.Globalization;
using System.Windows.Data;
using System.Windows.Media;
using DevicePulse.Models;

namespace DevicePulse.Converters;

public sealed class EventKindToBrushConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value is not DeviceEventKind kind)
        {
            return Brush("#6B7280");
        }

        return kind switch
        {
            DeviceEventKind.Connected => Brush("#12B886"),
            DeviceEventKind.Disconnected => Brush("#F76707"),
            DeviceEventKind.Changed => Brush("#228BE6"),
            _ => Brush("#868E96")
        };
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
        throw new NotSupportedException();

    private static SolidColorBrush Brush(string hex)
    {
        var brush = (SolidColorBrush)new BrushConverter().ConvertFromString(hex)!;
        brush.Freeze();
        return brush;
    }
}
