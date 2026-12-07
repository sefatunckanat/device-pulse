using System.Globalization;
using System.Windows.Data;

namespace DevicePulse.Converters;

public sealed class OnlineLabelConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) =>
        value is true ? "Bağlı" : "Çevrimiçi değil";

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
