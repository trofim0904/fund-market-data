using System.Globalization;
using System.Windows.Data;
using System.Windows.Media;

namespace FundMarket.Desktop.Converters;

public class ActionToBrushConverter : IValueConverter
{
    public Brush? BuyBrush { get; set; }

    public Brush? SellBrush { get; set; }

    public Brush? DefaultBrush { get; set; }

    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        var action = value?.ToString()?.Trim();
        if (string.Equals(action, Core.Constants.BuyAction, StringComparison.OrdinalIgnoreCase))
        {
            return BuyBrush;
        }
        if (string.Equals(action, Core.Constants.SellAction, StringComparison.OrdinalIgnoreCase))
        {
            return SellBrush;
        }
        return DefaultBrush;
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        return Binding.DoNothing;
    }
}
