using System.Globalization;
using System.Windows.Data;
using System.Windows.Media;

namespace FundMarket.Desktop.Converters;

public class NumericSignToBrushConverter : IValueConverter
{
    public Brush? PositiveBrush { get; set; }

    public Brush? NegativeBrush { get; set; }

    public Brush? NeutralBrush { get; set; }

    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value == null)
        {
            return NeutralBrush;
        }
        var numericValue = value switch
        {
            decimal d => d,
            double dbl => (decimal)dbl,
            float f => (decimal)f,
            int i => i,
            long l => l,
            _ => decimal.TryParse(value.ToString(), NumberStyles.Any, culture, out var parsed) ? parsed : 0m
        };
        if (numericValue > 0m)
        {
            return PositiveBrush;
        }
        if (numericValue < 0m)
        {
            return NegativeBrush;
        }
        return NeutralBrush;
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        return Binding.DoNothing;
    }
}
