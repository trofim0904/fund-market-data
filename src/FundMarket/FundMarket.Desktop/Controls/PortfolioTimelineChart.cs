using System.Collections;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using FundMarket.Core.Models;

namespace FundMarket.Desktop.Controls;

public class PortfolioTimelineChart : UserControl
{
    public static readonly DependencyProperty ItemsSourceProperty = DependencyProperty.Register(
        nameof(ItemsSource),
        typeof(IEnumerable),
        typeof(PortfolioTimelineChart),
        new PropertyMetadata(null, OnChartChanged));

    public static readonly DependencyProperty DisplayModeProperty = DependencyProperty.Register(
        nameof(DisplayMode),
        typeof(string),
        typeof(PortfolioTimelineChart),
        new PropertyMetadata("All", OnChartChanged));

    private readonly Grid _rootGrid;
    private readonly Canvas _canvas;

    public PortfolioTimelineChart()
    {
        _rootGrid = new Grid();
        _canvas = new Canvas { ClipToBounds = true };
        _rootGrid.Children.Add(_canvas);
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

    public string DisplayMode
    {
        get => (string)GetValue(DisplayModeProperty);
        set => SetValue(DisplayModeProperty, value);
    }

    private static void OnChartChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is PortfolioTimelineChart chart)
        {
            chart.RenderChart();
        }
    }

    private void RenderChart()
    {
        _canvas.Children.Clear();
        var points = ItemsSource?.OfType<PortfolioTimelinePoint>()
            .OrderBy(p => p.Date)
            .ToList() ?? [];
        if (points.Count == 0)
        {
            RenderEmptyState();
            return;
        }
        var width = ActualWidth;
        var height = ActualHeight;
        if (width < 120 || height < 80)
        {
            return;
        }
        var mode = DisplayMode ?? "All";
        var seriesList = BuildSeries(points, mode);
        const double leftPad = 62;
        const double rightPad = 18;
        const double topPad = 24;
        const double bottomPad = 26;
        var plotWidth = Math.Max(40, width - leftPad - rightPad);
        var plotHeight = Math.Max(30, height - topPad - bottomPad);
        var allValues = seriesList.SelectMany(s => s.Values).ToList();
        var rawMin = allValues.Count > 0 ? allValues.Min() : 0m;
        var rawMax = allValues.Count > 0 ? allValues.Max() : 100m;
        var minVal = Math.Min(0m, rawMin);
        var maxVal = Math.Max(0m, rawMax);
        if (maxVal == minVal)
        {
            maxVal = minVal + 100m;
        }
        else
        {
            var pad = (maxVal - minVal) * 0.12m;
            maxVal += pad;
            if (minVal < 0m)
            {
                minVal -= pad;
            }
        }
        DrawLegend(seriesList, width);
        DrawGridAndYAxis(leftPad, topPad, plotWidth, plotHeight, minVal, maxVal);
        DrawZeroBaseline(leftPad, topPad, plotWidth, plotHeight, minVal, maxVal);
        DrawXAxisLabels(points, leftPad, topPad + plotHeight, plotWidth);
        foreach (var series in seriesList)
        {
            DrawSeries(points, series, leftPad, topPad, plotWidth, plotHeight, minVal, maxVal);
        }
    }

    private void RenderEmptyState()
    {
        var width = ActualWidth > 0 ? ActualWidth : 400;
        var height = ActualHeight > 0 ? ActualHeight : 160;
        var text = new TextBlock
        {
            Text = "Load portfolio assets with buy/sell history to view activity and earnings over time.",
            Foreground = ChartThemeHelper.GetBrush(this, "Brush.TextSecondary", Color.FromRgb(0x9B, 0x8A, 0x97)),
            FontSize = 12,
            TextAlignment = TextAlignment.Center,
            TextWrapping = TextWrapping.Wrap,
            Width = Math.Max(120, width - 32)
        };
        Canvas.SetLeft(text, 16);
        Canvas.SetTop(text, Math.Max(10, height * 0.5 - 10));
        _canvas.Children.Add(text);
    }

    private List<TimelineSeries> BuildSeries(List<PortfolioTimelinePoint> points, string mode)
    {
        var investedColor = Color.FromRgb(0x00, 0xBC, 0xD4);
        var salesColor = Color.FromRgb(0xFF, 0x98, 0x00);
        var netColor = Color.FromRgb(0xA5, 0x3D, 0x7D);
        var lastRealized = points[^1].CumulativeRealizedPnL;
        var realizedColor = lastRealized < 0m ? Color.FromRgb(0xF4, 0x43, 0x36) : Color.FromRgb(0x4C, 0xAF, 0x50);
        if (string.Equals(mode, "Realized", StringComparison.OrdinalIgnoreCase))
        {
            return
            [
                new TimelineSeries("Realized PnL", points.Select(p => p.CumulativeRealizedPnL).ToList(), realizedColor, true, false)
            ];
        }
        if (string.Equals(mode, "CashFlow", StringComparison.OrdinalIgnoreCase))
        {
            return
            [
                new TimelineSeries("Cum. Invested", points.Select(p => p.CumulativeInvested).ToList(), investedColor, true, false),
                new TimelineSeries("Cum. Sales", points.Select(p => p.CumulativeSales).ToList(), salesColor, false, false),
                new TimelineSeries("Net Deployed", points.Select(p => p.NetCashDeployed).ToList(), netColor, false, true)
            ];
        }
        return
        [
            new TimelineSeries("Cum. Invested", points.Select(p => p.CumulativeInvested).ToList(), investedColor, true, false),
            new TimelineSeries("Cum. Sales", points.Select(p => p.CumulativeSales).ToList(), salesColor, false, false),
            new TimelineSeries("Realized PnL", points.Select(p => p.CumulativeRealizedPnL).ToList(), realizedColor, false, false)
        ];
    }

    private void DrawLegend(List<TimelineSeries> seriesList, double totalWidth)
    {
        var secondaryBrush = ChartThemeHelper.GetBrush(this, "Brush.TextSecondary", Color.FromRgb(0x9B, 0x8A, 0x97));
        var legendPanel = new StackPanel { Orientation = Orientation.Horizontal };
        foreach (var series in seriesList)
        {
            var swatch = new SolidColorBrush(series.Color);
            swatch.Freeze();
            legendPanel.Children.Add(new Border
            {
                Width = 10,
                Height = 3,
                Background = swatch,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 5, 0)
            });
            legendPanel.Children.Add(new TextBlock
            {
                Text = series.Label,
                FontSize = 10.5,
                Foreground = secondaryBrush,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 14, 0)
            });
        }
        legendPanel.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        Canvas.SetLeft(legendPanel, Math.Max(62, totalWidth - legendPanel.DesiredSize.Width - 10));
        Canvas.SetTop(legendPanel, 2);
        _canvas.Children.Add(legendPanel);
    }

    private void DrawGridAndYAxis(double leftPad, double topPad, double plotWidth, double plotHeight, decimal minVal, decimal maxVal)
    {
        var gridBrush = ChartThemeHelper.GetBrush(this, "Brush.Border", Color.FromRgb(0x3D, 0x15, 0x38));
        var secondaryBrush = ChartThemeHelper.GetBrush(this, "Brush.TextSecondary", Color.FromRgb(0x9B, 0x8A, 0x97));
        const int steps = 4;
        for (var i = 0; i <= steps; i++)
        {
            var ratio = (double)i / steps;
            var y = topPad + plotHeight * ratio;
            var val = maxVal - (maxVal - minVal) * (decimal)ratio;
            _canvas.Children.Add(new Line
            {
                X1 = leftPad,
                X2 = leftPad + plotWidth,
                Y1 = y,
                Y2 = y,
                Stroke = gridBrush,
                StrokeThickness = 1
            });
            var label = new TextBlock
            {
                Text = ChartThemeHelper.FormatCompactNumber(val),
                FontFamily = new FontFamily("Consolas"),
                FontSize = 10,
                Foreground = secondaryBrush,
                Width = leftPad - 8,
                TextAlignment = TextAlignment.Right
            };
            Canvas.SetLeft(label, 0);
            Canvas.SetTop(label, y - 7);
            _canvas.Children.Add(label);
        }
    }

    private void DrawZeroBaseline(double leftPad, double topPad, double plotWidth, double plotHeight, decimal minVal, decimal maxVal)
    {
        if (minVal >= 0m || maxVal <= 0m)
        {
            return;
        }
        var zeroY = MapY(0m, topPad, plotHeight, minVal, maxVal);
        _canvas.Children.Add(new Line
        {
            X1 = leftPad,
            X2 = leftPad + plotWidth,
            Y1 = zeroY,
            Y2 = zeroY,
            Stroke = ChartThemeHelper.GetBrush(this, "Brush.TextSecondary", Color.FromRgb(0x9B, 0x8A, 0x97)),
            StrokeThickness = 1,
            StrokeDashArray = [4, 3],
            Opacity = 0.65
        });
    }

    private void DrawXAxisLabels(List<PortfolioTimelinePoint> points, double leftPad, double axisY, double plotWidth)
    {
        var secondaryBrush = ChartThemeHelper.GetBrush(this, "Brush.TextSecondary", Color.FromRgb(0x9B, 0x8A, 0x97));
        var maxLabels = Math.Max(2, (int)(plotWidth / 95));
        var spanDays = (points[^1].Date - points[0].Date).TotalDays;
        var dateFormat = spanDays > 365 ? "yyyy-MM" : "MMM dd";
        if (points.Count == 1)
        {
            AddXAxisLabel(points[0].Date.ToString("yyyy-MM-dd"), leftPad + plotWidth * 0.5, axisY, secondaryBrush);
            return;
        }
        var labelCount = Math.Min(maxLabels, points.Count);
        var drawnIndices = new HashSet<int>();
        for (var i = 0; i < labelCount; i++)
        {
            var idx = labelCount == 1 ? 0 : (int)Math.Round(i * (points.Count - 1.0) / (labelCount - 1.0));
            if (!drawnIndices.Add(idx))
            {
                continue;
            }
            var x = MapX(idx, points.Count, leftPad, plotWidth);
            AddXAxisLabel(points[idx].Date.ToString(dateFormat), x, axisY, secondaryBrush);
        }
    }

    private void AddXAxisLabel(string text, double centerX, double axisY, Brush foreground)
    {
        const double labelWidth = 76;
        var label = new TextBlock
        {
            Text = text,
            FontFamily = new FontFamily("Consolas"),
            FontSize = 10,
            Foreground = foreground,
            Width = labelWidth,
            TextAlignment = TextAlignment.Center
        };
        var maxLeft = Math.Max(0, ActualWidth - labelWidth);
        Canvas.SetLeft(label, Math.Clamp(centerX - labelWidth * 0.5, 0, maxLeft));
        Canvas.SetTop(label, axisY + 6);
        _canvas.Children.Add(label);
    }

    private void DrawSeries(
        List<PortfolioTimelinePoint> points,
        TimelineSeries series,
        double leftPad,
        double topPad,
        double plotWidth,
        double plotHeight,
        decimal minVal,
        decimal maxVal)
    {
        var strokeBrush = new SolidColorBrush(series.Color);
        strokeBrush.Freeze();
        var coords = new PointCollection(points.Count);
        for (var i = 0; i < points.Count; i++)
        {
            var x = MapX(i, points.Count, leftPad, plotWidth);
            var y = MapY(series.Values[i], topPad, plotHeight, minVal, maxVal);
            coords.Add(new Point(x, y));
        }
        if (series.FillArea && coords.Count >= 2)
        {
            var baselineY = MapY(Math.Clamp(0m, minVal, maxVal), topPad, plotHeight, minVal, maxVal);
            var areaPoints = new PointCollection(coords.Count + 2) { new(coords[0].X, baselineY) };
            foreach (var pt in coords)
            {
                areaPoints.Add(pt);
            }
            areaPoints.Add(new Point(coords[^1].X, baselineY));
            _canvas.Children.Add(new Polygon
            {
                Points = areaPoints,
                Fill = ChartThemeHelper.CreateTintedBrush(series.Color, 0.14),
                IsHitTestVisible = false
            });
        }
        if (coords.Count >= 2)
        {
            var polyline = new Polyline
            {
                Points = coords,
                Stroke = strokeBrush,
                StrokeThickness = 2,
                StrokeLineJoin = PenLineJoin.Round,
                IsHitTestVisible = false
            };
            if (series.IsDashed)
            {
                polyline.StrokeDashArray = [4, 3];
            }
            _canvas.Children.Add(polyline);
        }
        var surfaceBrush = ChartThemeHelper.GetBrush(this, "Brush.Surface", Color.FromRgb(0x2E, 0x1C, 0x2B));
        var showVisibleDots = points.Count <= 28;
        for (var i = 0; i < coords.Count; i++)
        {
            var dotRadius = showVisibleDots ? 3.5 : 4.0;
            var dot = new Ellipse
            {
                Width = dotRadius * 2,
                Height = dotRadius * 2,
                Fill = showVisibleDots ? strokeBrush : Brushes.Transparent,
                Stroke = showVisibleDots ? surfaceBrush : Brushes.Transparent,
                StrokeThickness = 1.2,
                ToolTip = BuildPointTooltip(points[i])
            };
            dot.MouseEnter += (_, _) =>
            {
                dot.Fill = strokeBrush;
                dot.Stroke = Brushes.White;
            };
            dot.MouseLeave += (_, _) =>
            {
                dot.Fill = showVisibleDots ? strokeBrush : Brushes.Transparent;
                dot.Stroke = showVisibleDots ? surfaceBrush : Brushes.Transparent;
            };
            Canvas.SetLeft(dot, coords[i].X - dotRadius);
            Canvas.SetTop(dot, coords[i].Y - dotRadius);
            _canvas.Children.Add(dot);
        }
    }

    private static double MapX(int index, int count, double leftPad, double plotWidth)
    {
        if (count <= 1)
        {
            return leftPad + plotWidth * 0.5;
        }
        return leftPad + plotWidth * index / (count - 1.0);
    }

    private static double MapY(decimal value, double topPad, double plotHeight, decimal minVal, decimal maxVal)
    {
        var range = maxVal - minVal;
        if (range <= 0m)
        {
            return topPad + plotHeight * 0.5;
        }
        var normalized = (double)((value - minVal) / range);
        return topPad + plotHeight * (1.0 - Math.Clamp(normalized, 0.0, 1.0));
    }

    private static string BuildPointTooltip(PortfolioTimelinePoint point)
    {
        return $"{point.Date:yyyy-MM-dd}\nCum. Invested: {point.CumulativeInvested:N2}\nCum. Sales: {point.CumulativeSales:N2}\nNet Deployed: {point.NetCashDeployed:N2}\nRealized PnL: {point.CumulativeRealizedPnL:+#,##0.00;-#,##0.00;0.00}";
    }

    private sealed record TimelineSeries(string Label, List<decimal> Values, Color Color, bool FillArea, bool IsDashed);
}
