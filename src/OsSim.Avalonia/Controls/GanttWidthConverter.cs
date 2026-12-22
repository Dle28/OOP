using System.Globalization;
using Avalonia.Data.Converters;
namespace OsSim.Avalonia.Controls;
public sealed class GanttWidthConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) => value is IConvertible duration ? Math.Max(64, System.Convert.ToDouble(duration, culture) * 40) : 64d;
    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => throw new NotSupportedException();
}
