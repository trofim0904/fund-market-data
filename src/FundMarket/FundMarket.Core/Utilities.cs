using FundMarket.Core.Models;
using FundMarket.Database.Models;
using FundMarket.Reader.Model;

namespace FundMarket.Core;

public static class Utilities
{
    /// <summary>
    /// Builds a portfolio-level asset summary by aggregating purchases and sales,
    /// enriching data with ticker configuration and current market prices.
    /// </summary>
    public static IEnumerable<AssetSummaryItem> CreateAssetSummary(List<AssetPurchase> purchases, List<AssetSale> sales,
        List<Ticker> tickers, List<Asset> assets)
    {
        // Build fast lookup dictionaries to avoid repeated LINQ scans (O(n²))
        var salesByTicker = sales
            .Where(s => !string.IsNullOrWhiteSpace(s.Ticker))
            .GroupBy(s => s.Ticker!.Trim(), StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.ToList(), StringComparer.OrdinalIgnoreCase);
        var tickerByName = tickers.ToDictionary(t => t.Name, t => t, StringComparer.OrdinalIgnoreCase);
        var assetByTicker = assets.ToDictionary(a => a.Ticker, a => a, StringComparer.OrdinalIgnoreCase);
        // First pass: build summaries using FIFO open lots without Percent
        var summaries = purchases
            .Where(p => !string.IsNullOrWhiteSpace(p.Ticker))
            .GroupBy(p => p.Ticker!.Trim(), StringComparer.OrdinalIgnoreCase)
            .Select(g =>
            {
                var ticker = g.Key;
                var tickerPurchases = g.ToList();
                var tickerSales = salesByTicker.GetValueOrDefault(ticker) ?? [];
                var position = PortfolioAnalyticsCalculator.ComputeTickerPosition(ticker, tickerPurchases, tickerSales);
                var currentPrice = assetByTicker.TryGetValue(ticker, out var asset) ? asset.CurrentPrice : decimal.Zero;
                return new AssetSummaryItem
                {
                    Ticker = ticker,
                    ExpectedPercent = tickerByName.TryGetValue(ticker, out var tickerCfg)
                        ? tickerCfg.ExpectedPercent : null,
                    Qty = position.OpenQty,
                    AvgPrice = position.OpenAvgPrice,
                    PurchaseTotal = position.OpenCostBasis,
                    CurrentPrice = currentPrice,
                    // Percent calculated in second pass
                    Percent = 0m
                };
            })
            .Where(s => s.Qty > decimal.Zero)
            .ToList();
        SetAssetSummaryItemsPercent(summaries);
        return summaries;
    }

    public static void SetAssetSummaryItemsPercent(List<AssetSummaryItem> summaries)
    {
        var totalMarketValue = summaries.Sum(s => s.Qty * s.CurrentPrice);
        if (!(totalMarketValue > decimal.Zero))
        {
           return;
        }
        foreach (var summary in summaries)
        {
            summary.Percent = decimal.Round(
                (summary.Qty!.Value * summary.CurrentPrice!.Value) / totalMarketValue.Value * 100m,
                2,
                MidpointRounding.AwayFromZero);
        }
    }

    /// <summary>
    /// Calculates the weighted average purchase price for a list of asset purchases.
    /// </summary>
    /// <param name="list">The list of purchases to calculate the average price from.</param>
    /// <returns>The weighted average price, rounded to 3 decimal places.</returns>
    public static decimal GetAvgPrice(List<AssetPurchase> list)
    {
        var totalQty = decimal.Zero;
        var totalCost = decimal.Zero;
        foreach (var purchase in list)
        {
            totalQty += purchase.Qty;
            totalCost += purchase.Qty * purchase.Price;
        }
        return totalQty == 0 ? 0 : decimal.Round(totalCost / totalQty, 3);
    }
}