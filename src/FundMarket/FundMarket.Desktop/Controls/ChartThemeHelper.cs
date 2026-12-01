using System.Windows;
using System.Windows.Media;

namespace FundMarket.Desktop.Controls;

internal static class ChartThemeHelper
{
    private static readonly Color[] SliceColors =
    [
        Color.FromRgb(0x89, 0x31, 0x68), // Primary
        Color.FromRgb(0x00, 0xBC, 0xD4), // Accent2 (Cyan)
        Color.FromRgb(0x9C, 0x27, 0xB0), // Accent1 (Purple)
        Color.FromRgb(0x4C, 0xAF, 0x50), // Success (Green)
        Color.FromRgb(0xFF, 0x98, 0x00), // Warning (Amber)
        Color.FromRgb(0xFF, 0xEB, 0x3B), // Accent3 (Yellow)
        Color.FromRgb(0xFF, 0x57, 0x22), // Accent4 (Deep Orange)
        Color.FromRgb(0xA5, 0x3D, 0x7D)  // PrimaryHover
    ];

    public static Brush GetBrush(FrameworkElement owner, string resourceKey, Color fallbackColor)
    {
        if (owner.TryFindResource(resourceKey) is Brush brush)
        {
            return brush;
        }
        var fallback = new SolidColorBrush(fallbackColor);
        fallback.Freeze();
        return fallback;
    }

    public static Brush GetSliceBrush(int index)
    {
        var color = SliceColors[Math.Abs(index) % SliceColors.Length];
        var brush = new SolidColorBrush(color);
        brush.Freeze();
        return brush;
    }

    public static Brush CreateTintedBrush(Color color, double opacity)
    {
        var brush = new SolidColorBrush(color) { Opacity = opacity };
        brush.Freeze();
        return brush;
    }

    public static string FormatCompactNumber(decimal value)
    {
        var abs = Math.Abs(value);
        if (abs >= 1_000_000m)
        {
            return $"{value / 1_000_000m:0.##}M";
        }
        if (abs >= 1_000m)
        {
            return $"{value / 1_000m:0.#}k";
        }
        return $"{value:0.##}";
    }
}
