using System.Globalization;
using System.Windows.Data;
using System.Windows.Media;

namespace FundMarket.Desktop.Converters;

public class RiskPercentToBrushConverter : IValueConverter
{
    public Brush? LowBrush { get; set; }

    public Brush? MediumBrush { get; set; }

    public Brush? HighBrush { get; set; }

    public Brush? NullBrush { get; set; }

    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value == null)
        {
            return NullBrush;
        }
        decimal risk;
        if (value is decimal d)
        {
            risk = d;
        }
        else if (!decimal.TryParse(value.ToString(), NumberStyles.Any, culture, out risk))
        {
            return NullBrush;
        }
        if (risk <= 30m)
        {
            return LowBrush;
        }
        if (risk <= 60m)
        {
            return MediumBrush;
        }
        return HighBrush;
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        return Binding.DoNothing;
    }
}
