using System.Collections;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using FundMarket.Core.Models;

namespace FundMarket.Desktop.Controls;

public class AllocationComparisonChart : UserControl
{
    public static readonly DependencyProperty ItemsSourceProperty = DependencyProperty.Register(
        nameof(ItemsSource),
        typeof(IEnumerable),
        typeof(AllocationComparisonChart),
        new PropertyMetadata(null, OnChartDataChanged));

    public static readonly DependencyProperty TotalValueProperty = DependencyProperty.Register(
        nameof(TotalValue),
        typeof(decimal?),
        typeof(AllocationComparisonChart),
        new PropertyMetadata(null, OnChartDataChanged));

    private readonly Grid _rootGrid;

    public AllocationComparisonChart()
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

    public decimal? TotalValue
    {
        get => (decimal?)GetValue(TotalValueProperty);
        set => SetValue(TotalValueProperty, value);
    }

    private static void OnChartDataChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is AllocationComparisonChart chart)
        {
            chart.RenderChart();
        }
    }

    private void RenderChart()
    {
        _rootGrid.Children.Clear();
        _rootGrid.ColumnDefinitions.Clear();
        var items = ItemsSource?.OfType<AssetSummaryItem>()
            .Where(item => !string.IsNullOrWhiteSpace(item.Ticker))
            .OrderByDescending(item => item.Percent ?? 0m)
            .ThenByDescending(item => item.ExpectedPercent ?? 0m)
            .ToList() ?? [];
        if (items.Count == 0)
        {
            _rootGrid.Children.Add(CreateEmptyState());
            return;
        }
        var showDonut = ActualWidth <= 0 || ActualWidth >= 370;
        if (showDonut)
        {
            _rootGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(168) });
            _rootGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(12) });
            _rootGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            var donutPanel = BuildDonutVisual(items);
            Grid.SetColumn(donutPanel, 0);
            _rootGrid.Children.Add(donutPanel);
            var barsPanel = BuildComparisonList(items);
            Grid.SetColumn(barsPanel, 2);
            _rootGrid.Children.Add(barsPanel);
        }
        else
        {
            _rootGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            var barsPanel = BuildComparisonList(items);
            Grid.SetColumn(barsPanel, 0);
            _rootGrid.Children.Add(barsPanel);
        }
    }

    private FrameworkElement CreateEmptyState()
    {
        return new TextBlock
        {
            Text = "Load portfolio assets to view actual vs. target allocation.",
            Foreground = ChartThemeHelper.GetBrush(this, "Brush.TextSecondary", Color.FromRgb(0x9B, 0x8A, 0x97)),
            FontSize = 12,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            TextWrapping = TextWrapping.Wrap,
            TextAlignment = TextAlignment.Center,
            Margin = new Thickness(16)
        };
    }

    private FrameworkElement BuildDonutVisual(List<AssetSummaryItem> items)
    {
        var container = new Grid { Width = 156, Height = 156, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        var canvas = new Canvas { Width = 156, Height = 156 };
        var center = new Point(78, 78);
        const double outerRadius = 70;
        const double innerRadius = 46;
        var totalPercent = items.Sum(i => Math.Max(0m, i.Percent ?? 0m));
        if (totalPercent <= 0m)
        {
            var emptyRing = new Ellipse
            {
                Width = outerRadius * 2,
                Height = outerRadius * 2,
                Stroke = ChartThemeHelper.GetBrush(this, "Brush.SurfaceLight", Color.FromRgb(0x4A, 0x19, 0x42)),
                StrokeThickness = outerRadius - innerRadius
            };
            Canvas.SetLeft(emptyRing, center.X - outerRadius);
            Canvas.SetTop(emptyRing, center.Y - outerRadius);
            canvas.Children.Add(emptyRing);
        }
        else
        {
            var nonZeroItems = items.Select((item, idx) => (Item: item, Index: idx))
                .Where(entry => (entry.Item.Percent ?? 0m) > 0m)
                .ToList();
            if (nonZeroItems.Count == 1)
            {
                var single = nonZeroItems[0];
                var ring = new Ellipse
                {
                    Width = (outerRadius + innerRadius),
                    Height = (outerRadius + innerRadius),
                    Stroke = ChartThemeHelper.GetSliceBrush(single.Index),
                    StrokeThickness = outerRadius - innerRadius,
                    ToolTip = BuildItemTooltip(single.Item)
                };
                var midRadius = (outerRadius + innerRadius) / 2.0;
                Canvas.SetLeft(ring, center.X - midRadius);
                Canvas.SetTop(ring, center.Y - midRadius);
                canvas.Children.Add(ring);
            }
            else
            {
                var startAngle = -90.0;
                var separatorBrush = ChartThemeHelper.GetBrush(this, "Brush.Surface", Color.FromRgb(0x2E, 0x1C, 0x2B));
                foreach (var (item, idx) in nonZeroItems)
                {
                    var fraction = (double)((item.Percent ?? 0m) / totalPercent);
                    var sweepAngle = Math.Min(359.5, fraction * 360.0);
                    var slice = CreateDonutSlice(center, outerRadius, innerRadius, startAngle, sweepAngle, ChartThemeHelper.GetSliceBrush(idx), separatorBrush);
                    slice.ToolTip = BuildItemTooltip(item);
                    canvas.Children.Add(slice);
                    startAngle += sweepAngle;
                }
            }
        }
        container.Children.Add(canvas);
        var centerInfo = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, IsHitTestVisible = false };
        centerInfo.Children.Add(new TextBlock
        {
            Text = "HOLDINGS",
            FontSize = 9,
            FontWeight = FontWeights.Bold,
            Foreground = ChartThemeHelper.GetBrush(this, "Brush.TextSecondary", Color.FromRgb(0x9B, 0x8A, 0x97)),
            HorizontalAlignment = HorizontalAlignment.Center
        });
        centerInfo.Children.Add(new TextBlock
        {
            Text = items.Count.ToString(),
            FontFamily = new FontFamily("Consolas"),
            FontSize = 20,
            FontWeight = FontWeights.Bold,
            Foreground = ChartThemeHelper.GetBrush(this, "Brush.Text", Color.FromRgb(0xEA, 0xEA, 0xEA)),
            HorizontalAlignment = HorizontalAlignment.Center,
            Margin = new Thickness(0, 1, 0, 1)
        });
        if (TotalValue.HasValue)
        {
            centerInfo.Children.Add(new TextBlock
            {
                Text = ChartThemeHelper.FormatCompactNumber(TotalValue.Value),
                FontFamily = new FontFamily("Consolas"),
                FontSize = 10.5,
                Foreground = ChartThemeHelper.GetBrush(this, "Brush.TextSecondary", Color.FromRgb(0x9B, 0x8A, 0x97)),
                HorizontalAlignment = HorizontalAlignment.Center
            });
        }
        container.Children.Add(centerInfo);
        return container;
    }

    private static Path CreateDonutSlice(Point center, double outerRadius, double innerRadius, double startAngleDeg, double sweepAngleDeg, Brush fill, Brush stroke)
    {
        var startRad = startAngleDeg * Math.PI / 180.0;
        var endRad = (startAngleDeg + sweepAngleDeg) * Math.PI / 180.0;
        var isLargeArc = sweepAngleDeg > 180.0;
        var outerStart = new Point(center.X + outerRadius * Math.Cos(startRad), center.Y + outerRadius * Math.Sin(startRad));
        var outerEnd = new Point(center.X + outerRadius * Math.Cos(endRad), center.Y + outerRadius * Math.Sin(endRad));
        var innerEnd = new Point(center.X + innerRadius * Math.Cos(endRad), center.Y + innerRadius * Math.Sin(endRad));
        var innerStart = new Point(center.X + innerRadius * Math.Cos(startRad), center.Y + innerRadius * Math.Sin(startRad));
        var figure = new PathFigure { StartPoint = outerStart, IsClosed = true };
        figure.Segments.Add(new ArcSegment(outerEnd, new Size(outerRadius, outerRadius), 0, isLargeArc, SweepDirection.Clockwise, true));
        figure.Segments.Add(new LineSegment(innerEnd, true));
        figure.Segments.Add(new ArcSegment(innerStart, new Size(innerRadius, innerRadius), 0, isLargeArc, SweepDirection.Counterclockwise, true));
        var geometry = new PathGeometry();
        geometry.Figures.Add(figure);
        var path = new Path
        {
            Data = geometry,
            Fill = fill,
            Stroke = stroke,
            StrokeThickness = 1.5
        };
        path.MouseEnter += (_, _) => path.Opacity = 0.82;
        path.MouseLeave += (_, _) => path.Opacity = 1.0;
        return path;
    }

    private FrameworkElement BuildComparisonList(List<AssetSummaryItem> items)
    {
        var container = new Grid();
        container.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        container.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        var legend = BuildLegendRow();
        Grid.SetRow(legend, 0);
        container.Children.Add(legend);
        var maxPercent = Math.Max(10m, items.Max(i => Math.Max(i.Percent ?? 0m, i.ExpectedPercent ?? 0m)));
        var scaleMax = Math.Ceiling(maxPercent / 10m) * 10m;
        if (scaleMax < 10m)
        {
            scaleMax = 10m;
        }
        var stack = new StackPanel { Margin = new Thickness(0, 4, 4, 0) };
        for (var idx = 0; idx < items.Count; idx++)
        {
            stack.Children.Add(BuildAllocationRow(items[idx], idx, scaleMax));
        }
        var scrollViewer = new ScrollViewer
        {
            Content = stack,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled
        };
        Grid.SetRow(scrollViewer, 1);
        container.Children.Add(scrollViewer);
        return container;
    }

    private FrameworkElement BuildLegendRow()
    {
        var textSecondary = ChartThemeHelper.GetBrush(this, "Brush.TextSecondary", Color.FromRgb(0x9B, 0x8A, 0x97));
        var panel = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 0, 4, 4) };
        panel.Children.Add(new Border
        {
            Width = 9,
            Height = 9,
            CornerRadius = new CornerRadius(1),
            Background = ChartThemeHelper.GetBrush(this, "Brush.Accent2", Color.FromRgb(0x00, 0xBC, 0xD4)),
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 5, 0)
        });
        panel.Children.Add(new TextBlock
        {
            Text = "Actual %",
            FontSize = 10.5,
            Foreground = textSecondary,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 12, 0)
        });
        panel.Children.Add(new Border
        {
            Width = 2,
            Height = 11,
            Background = ChartThemeHelper.GetBrush(this, "Brush.Accent3", Color.FromRgb(0xFF, 0xEB, 0x3B)),
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 5, 0)
        });
        panel.Children.Add(new TextBlock
        {
            Text = "Target %",
            FontSize = 10.5,
            Foreground = textSecondary,
            VerticalAlignment = VerticalAlignment.Center
        });
        return panel;
    }

    private FrameworkElement BuildAllocationRow(AssetSummaryItem item, int index, decimal scaleMax)
    {
        var actual = Math.Max(0m, item.Percent ?? 0m);
        var expected = Math.Max(0m, item.ExpectedPercent ?? 0m);
        var drift = Math.Round(actual, 1, MidpointRounding.AwayFromZero) - Math.Round(expected, 1, MidpointRounding.AwayFromZero);
        var sliceBrush = ChartThemeHelper.GetSliceBrush(index);
        var textBrush = ChartThemeHelper.GetBrush(this, "Brush.Text", Color.FromRgb(0xEA, 0xEA, 0xEA));
        var secondaryBrush = ChartThemeHelper.GetBrush(this, "Brush.TextSecondary", Color.FromRgb(0x9B, 0x8A, 0x97));
        var trackBrush = ChartThemeHelper.GetBrush(this, "Brush.InputBackground", Color.FromRgb(0x05, 0x04, 0x04));
        var targetMarkerBrush = ChartThemeHelper.GetBrush(this, "Brush.Accent3", Color.FromRgb(0xFF, 0xEB, 0x3B));
        var driftBrush = GetDriftBrush(drift);
        var rowWrapper = new Border
        {
            Background = Brushes.Transparent,
            Padding = new Thickness(4, 3, 4, 5),
            CornerRadius = new CornerRadius(2),
            ToolTip = BuildItemTooltip(item)
        };
        var hoverBrush = ChartThemeHelper.GetBrush(this, "Brush.HeaderBand", Color.FromRgb(0x4A, 0x19, 0x42));
        rowWrapper.MouseEnter += (_, _) => rowWrapper.Background = hoverBrush;
        rowWrapper.MouseLeave += (_, _) => rowWrapper.Background = Brushes.Transparent;
        var rowStack = new StackPanel();
        var headerGrid = new Grid { Margin = new Thickness(0, 0, 0, 3) };
        headerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        headerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var leftLabel = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        leftLabel.Children.Add(new Border
        {
            Width = 8,
            Height = 8,
            CornerRadius = new CornerRadius(1),
            Background = sliceBrush,
            Margin = new Thickness(0, 0, 6, 0),
            VerticalAlignment = VerticalAlignment.Center
        });
        leftLabel.Children.Add(new TextBlock
        {
            Text = item.Ticker,
            FontWeight = FontWeights.Bold,
            FontSize = 11.5,
            Foreground = textBrush,
            VerticalAlignment = VerticalAlignment.Center
        });
        Grid.SetColumn(leftLabel, 0);
        headerGrid.Children.Add(leftLabel);
        var rightStats = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        rightStats.Children.Add(new TextBlock
        {
            Text = $"{actual:0.0}%",
            FontFamily = new FontFamily("Consolas"),
            FontSize = 11,
            FontWeight = FontWeights.Bold,
            Foreground = textBrush
        });
        rightStats.Children.Add(new TextBlock
        {
            Text = $" / {expected:0.0}%",
            FontFamily = new FontFamily("Consolas"),
            FontSize = 10.5,
            Foreground = secondaryBrush,
            Margin = new Thickness(0, 0, 6, 0)
        });
        rightStats.Children.Add(new TextBlock
        {
            Text = $"({drift:+0.0;-0.0;0.0}%)",
            FontFamily = new FontFamily("Consolas"),
            FontSize = 10.5,
            FontWeight = FontWeights.SemiBold,
            Foreground = driftBrush
        });
        Grid.SetColumn(rightStats, 1);
        headerGrid.Children.Add(rightStats);
        rowStack.Children.Add(headerGrid);
        var barHost = new Grid { Height = 10 };
        barHost.Children.Add(new Border
        {
            Background = trackBrush,
            CornerRadius = new CornerRadius(2),
            Height = 8,
            VerticalAlignment = VerticalAlignment.Center
        });
        var actualBar = new Border
        {
            Background = sliceBrush,
            CornerRadius = new CornerRadius(2),
            Height = 8,
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Center
        };
        var expectedMarker = new Border
        {
            Width = 2.5,
            Height = 12,
            Background = targetMarkerBrush,
            CornerRadius = new CornerRadius(1),
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Center
        };
        barHost.Children.Add(actualBar);
        barHost.Children.Add(expectedMarker);
        barHost.SizeChanged += (_, args) =>
        {
            var availableWidth = Math.Max(0, args.NewSize.Width);
            var actualRatio = Math.Clamp((double)(actual / scaleMax), 0.0, 1.0);
            var expectedRatio = Math.Clamp((double)(expected / scaleMax), 0.0, 1.0);
            actualBar.Width = availableWidth * actualRatio;
            var markerX = Math.Clamp(availableWidth * expectedRatio - 1.25, 0, Math.Max(0, availableWidth - 2.5));
            expectedMarker.Margin = new Thickness(markerX, 0, 0, 0);
            expectedMarker.Visibility = expected > 0m ? Visibility.Visible : Visibility.Collapsed;
        };
        rowStack.Children.Add(barHost);
        rowWrapper.Child = rowStack;
        return rowWrapper;
    }

    private Brush GetDriftBrush(decimal drift)
    {
        var absDrift = Math.Abs(drift);
        if (absDrift <= 2m)
        {
            return ChartThemeHelper.GetBrush(this, "Brush.Success", Color.FromRgb(0x4C, 0xAF, 0x50));
        }
        if (absDrift <= 5m)
        {
            return ChartThemeHelper.GetBrush(this, "Brush.Warning", Color.FromRgb(0xFF, 0x98, 0x00));
        }
        return ChartThemeHelper.GetBrush(this, "Brush.Error", Color.FromRgb(0xF4, 0x43, 0x36));
    }

    private static string BuildItemTooltip(AssetSummaryItem item)
    {
        var actual = item.Percent ?? 0m;
        var expected = item.ExpectedPercent ?? 0m;
        var drift = actual - expected;
        var value = item.CurrentValue ?? 0m;
        return $"{item.Ticker}\nActual: {actual:N2}%\nExpected: {expected:N2}%\nDrift: {drift:+0.00;-0.00;0.00}%\nMarket Value: {value:N2}";
    }
}
