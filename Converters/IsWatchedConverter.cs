using System.Globalization;
using System.Windows.Data;
using DevicePulse.Models;
using DevicePulse.Services;

namespace DevicePulse.Converters;

public sealed class IsWatchedConverter : IMultiValueConverter
{
    public object Convert(object[] values, Type targetType, object parameter, CultureInfo culture)
    {
        if (values.Length < 2 || values[0] is not DeviceInfo device)
        {
            return false;
        }

        if (values[1] is not IEnumerable<WatchedDevice> watches)
        {
            return false;
        }

        return DeviceWatchMatcher.MatchesAny(watches, device);
    }

    public object[] ConvertBack(object value, Type[] targetTypes, object parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
