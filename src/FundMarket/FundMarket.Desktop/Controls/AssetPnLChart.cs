using System.Collections;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using FundMarket.Core.Models;

namespace FundMarket.Desktop.Controls;

public class AssetPnLChart : UserControl
{
    public static readonly DependencyProperty ItemsSourceProperty = DependencyProperty.Register(
        nameof(ItemsSource),
        typeof(IEnumerable),
        typeof(AssetPnLChart),
        new PropertyMetadata(null, OnItemsSourceChanged));

    private readonly Grid _rootGrid;

    public AssetPnLChart()
    {
        _rootGrid = new Grid();
        Content = _rootGrid;
        ClipToBounds = true;
        Loaded += (_, _) => RenderChart();
        SizeChanged += (_, _) => RenderChart();
    }

    public IEnumerable? ItemsSource
    {
        get => (IEnumerable?)GetValue(ItemsSourceProperty);
        set => SetValue(ItemsSourceProperty, value);
    }

    private static void OnItemsSourceChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is AssetPnLChart chart)
        {
            chart.RenderChart();
        }
    }

    private void RenderChart()
    {
        _rootGrid.Children.Clear();
        var items = ItemsSource?.OfType<AssetSummaryItem>()
            .Where(item => !string.IsNullOrWhiteSpace(item.Ticker))
            .OrderByDescending(item => item.Difference ?? 0m)
            .ToList() ?? [];
        if (items.Count == 0)
        {
            _rootGrid.Children.Add(new TextBlock
            {
                Text = "Load portfolio assets to view per-asset gain / loss.",
                Foreground = ChartThemeHelper.GetBrush(this, "Brush.TextSecondary", Color.FromRgb(0x9B, 0x8A, 0x97)),
                FontSize = 12,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                TextWrapping = TextWrapping.Wrap,
                TextAlignment = TextAlignment.Center,
                Margin = new Thickness(16)
            });
            return;
        }
        var maxPositive = items.Max(i => Math.Max(0m, i.Difference ?? 0m));
        var maxNegative = items.Max(i => Math.Max(0m, -(i.Difference ?? 0m)));
        var hasPositive = maxPositive > 0m;
        var hasNegative = maxNegative > 0m;
        var maxAbs = Math.Max(1m, Math.Max(maxPositive, maxNegative));
        var stack = new StackPanel { Margin = new Thickness(0, 2, 4, 2) };
        foreach (var item in items)
        {
            stack.Children.Add(BuildPnLRow(item, maxAbs, hasPositive, hasNegative));
        }
        var scrollViewer = new ScrollViewer
        {
            Content = stack,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled
        };
        _rootGrid.Children.Add(scrollViewer);
    }

    private FrameworkElement BuildPnLRow(AssetSummaryItem item, decimal maxAbs, bool hasPositive, bool hasNegative)
    {
        var diff = item.Difference ?? 0m;
        var isPositive = diff >= 0m;
        var successBrush = ChartThemeHelper.GetBrush(this, "Brush.Success", Color.FromRgb(0x4C, 0xAF, 0x50));
        var errorBrush = ChartThemeHelper.GetBrush(this, "Brush.Error", Color.FromRgb(0xF4, 0x43, 0x36));
        var textBrush = ChartThemeHelper.GetBrush(this, "Brush.Text", Color.FromRgb(0xEA, 0xEA, 0xEA));
        var secondaryBrush = ChartThemeHelper.GetBrush(this, "Brush.TextSecondary", Color.FromRgb(0x9B, 0x8A, 0x97));
        var trackBrush = ChartThemeHelper.GetBrush(this, "Brush.InputBackground", Color.FromRgb(0x05, 0x04, 0x04));
        var axisBrush = ChartThemeHelper.GetBrush(this, "Brush.SurfaceLight", Color.FromRgb(0x4A, 0x19, 0x42));
        var valueBrush = diff == 0m ? secondaryBrush : isPositive ? successBrush : errorBrush;
        var rowBorder = new Border
        {
            Background = Brushes.Transparent,
            CornerRadius = new CornerRadius(2),
            Padding = new Thickness(4, 4, 4, 4),
            ToolTip = BuildTooltip(item)
        };
        var hoverBrush = ChartThemeHelper.GetBrush(this, "Brush.HeaderBand", Color.FromRgb(0x4A, 0x19, 0x42));
        rowBorder.MouseEnter += (_, _) => rowBorder.Background = hoverBrush;
        rowBorder.MouseLeave += (_, _) => rowBorder.Background = Brushes.Transparent;
        var grid = new Grid { Height = 24 };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(60) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(8) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(8) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(136) });
        var tickerText = new TextBlock
        {
            Text = item.Ticker,
            FontWeight = FontWeights.Bold,
            FontSize = 11.5,
            Foreground = textBrush,
            VerticalAlignment = VerticalAlignment.Center,
            TextTrimming = TextTrimming.CharacterEllipsis
        };
        Grid.SetColumn(tickerText, 0);
        grid.Children.Add(tickerText);
        var barHost = new Grid { VerticalAlignment = VerticalAlignment.Center, Height = 16 };
        barHost.Children.Add(new Border
        {
            Background = trackBrush,
            CornerRadius = new CornerRadius(2),
            Height = 12,
            VerticalAlignment = VerticalAlignment.Center
        });
        var barElement = new Border
        {
            Background = valueBrush,
            CornerRadius = new CornerRadius(2),
            Height = 12,
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Center
        };
        var zeroAxis = new Border
        {
            Width = 1.5,
            Height = 18,
            Background = axisBrush,
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Center
        };
        barHost.Children.Add(barElement);
        barHost.Children.Add(zeroAxis);
        barHost.SizeChanged += (_, args) =>
        {
            var width = Math.Max(0, args.NewSize.Width);
            double zeroX;
            double maxBarSpan;
            if (hasPositive && hasNegative)
            {
                zeroX = width * 0.5;
                maxBarSpan = width * 0.5;
            }
            else if (hasNegative)
            {
                zeroX = Math.Max(0, width - 2);
                maxBarSpan = Math.Max(0, width - 2);
            }
            else
            {
                zeroX = 0;
                maxBarSpan = Math.Max(0, width - 2);
            }
            zeroAxis.Margin = new Thickness(Math.Clamp(zeroX - 0.75, 0, Math.Max(0, width - 1.5)), 0, 0, 0);
            var ratio = Math.Clamp((double)(Math.Abs(diff) / maxAbs), 0.0, 1.0);
            var barWidth = diff == 0m ? 0 : Math.Max(3.0, maxBarSpan * ratio);
            barElement.Width = barWidth;
            var left = diff >= 0m ? zeroX : Math.Max(0, zeroX - barWidth);
            barElement.Margin = new Thickness(left, 0, 0, 0);
        };
        Grid.SetColumn(barHost, 2);
        grid.Children.Add(barHost);
        var valuePanel = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Center
        };
        valuePanel.Children.Add(new TextBlock
        {
            Text = $"{diff:+#,##0.00;-#,##0.00;0.00}",
            FontFamily = new FontFamily("Consolas"),
            FontSize = 11.5,
            FontWeight = FontWeights.SemiBold,
            Foreground = valueBrush
        });
        if (item.ReturnPercent.HasValue)
        {
            valuePanel.Children.Add(new TextBlock
            {
                Text = $" ({item.ReturnPercent.Value:+0.#;-0.#;0}%)",
                FontFamily = new FontFamily("Consolas"),
                FontSize = 10,
                Foreground = secondaryBrush,
                VerticalAlignment = VerticalAlignment.Center
            });
        }
        Grid.SetColumn(valuePanel, 4);
        grid.Children.Add(valuePanel);
        rowBorder.Child = grid;
        return rowBorder;
    }

    private static string BuildTooltip(AssetSummaryItem item)
    {
        var cost = item.PurchaseTotal ?? 0m;
        var current = item.CurrentValue ?? 0m;
        var diff = item.Difference ?? 0m;
        var ret = item.ReturnPercent.HasValue ? $"{item.ReturnPercent.Value:+0.00;-0.00;0.00}%" : "—";
        return $"{item.Ticker}\nCost Basis: {cost:N2}\nCurrent Value: {current:N2}\nUnrealized PnL: {diff:+#,##0.00;-#,##0.00;0.00}\nReturn: {ret}";
    }
}
