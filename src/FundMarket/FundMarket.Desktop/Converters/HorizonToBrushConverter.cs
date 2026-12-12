using System.Globalization;
using System.Windows.Data;
using System.Windows.Media;

namespace FundMarket.Desktop.Converters;

public class HorizonToBrushConverter : IValueConverter
{
    public Brush? ShortBrush { get; set; }

    public Brush? MidBrush { get; set; }

    public Brush? LongBrush { get; set; }

    public Brush? DefaultBrush { get; set; }

    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        var horizon = value?.ToString()?.Trim();
        if (string.Equals(horizon, Constants.ShortTermHorizon, StringComparison.OrdinalIgnoreCase))
        {
            return ShortBrush;
        }
        if (string.Equals(horizon, Constants.MidTermHorizon, StringComparison.OrdinalIgnoreCase))
        {
            return MidBrush;
        }
        if (string.Equals(horizon, Constants.LongTermHorizon, StringComparison.OrdinalIgnoreCase))
        {
            return LongBrush;
        }
        return DefaultBrush;
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        return Binding.DoNothing;
    }
}
