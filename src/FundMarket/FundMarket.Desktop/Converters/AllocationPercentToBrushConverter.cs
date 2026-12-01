using System.Globalization;
using System.Windows.Data;
using System.Windows.Media;

namespace FundMarket.Desktop.Converters;

public class AllocationPercentToBrushConverter : IValueConverter
{
    public Brush? ExactBrush { get; set; }

    public Brush? UnderBrush { get; set; }

    public Brush? OverBrush { get; set; }

    public Brush? ZeroBrush { get; set; }

    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is not decimal percent)
        {
            return ZeroBrush;
        }
        if (percent == 100m)
        {
            return ExactBrush;
        }
        if (percent > 100m)
        {
            return OverBrush;
        }
        if (percent > 0m)
        {
            return UnderBrush;
        }
        return ZeroBrush;
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        return Binding.DoNothing;
    }
}
