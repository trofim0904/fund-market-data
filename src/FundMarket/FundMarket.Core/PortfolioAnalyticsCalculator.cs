using FundMarket.Core.Models;
using FundMarket.Database.Models;

namespace FundMarket.Core;

public static class PortfolioAnalyticsCalculator
{
    public static TickerPositionResult ComputeTickerPosition(
        string ticker,
        IReadOnlyCollection<AssetPurchase> purchases,
        IReadOnlyCollection<AssetSale> sales)
    {
        var events = new List<TradeEvent>(purchases.Count + sales.Count);
        foreach (var purchase in purchases)
        {
            if (purchase.Qty > decimal.Zero)
            {
                events.Add(new TradeEvent(purchase.Id, purchase.Date, purchase.Qty, purchase.Price, false));
            }
        }
        foreach (var sale in sales)
        {
            if (sale.Qty > decimal.Zero)
            {
                events.Add(new TradeEvent(sale.Id, sale.Date, sale.Qty, sale.Price, true));
            }
        }
        events.Sort(CompareTradeEvents);
        var openLots = new Queue<BuyLot>();
        var realizedTrades = new List<RealizedTradeItem>();
        foreach (var tradeEvent in events)
        {
            if (!tradeEvent.IsSale)
            {
                openLots.Enqueue(new BuyLot(tradeEvent.Qty, tradeEvent.Price));
                continue;
            }
            var remainingToSell = tradeEvent.Qty;
            var matchedCost = decimal.Zero;
            while (remainingToSell > decimal.Zero && openLots.Count > 0)
            {
                var lot = openLots.Peek();
                var consumedQty = Math.Min(remainingToSell, lot.RemainingQty);
                matchedCost += consumedQty * lot.UnitPrice;
                lot.RemainingQty -= consumedQty;
                remainingToSell -= consumedQty;
                if (lot.RemainingQty <= decimal.Zero)
                {
                    openLots.Dequeue();
                }
            }
            var sellProceeds = tradeEvent.Qty * tradeEvent.Price;
            var realizedPnL = sellProceeds - matchedCost;
            var avgBuyPrice = tradeEvent.Qty > decimal.Zero
                ? Math.Round(matchedCost / tradeEvent.Qty, 3, MidpointRounding.AwayFromZero)
                : decimal.Zero;
            var returnPercent = matchedCost > decimal.Zero
                ? Math.Round(realizedPnL / matchedCost * 100m, 2, MidpointRounding.AwayFromZero)
                : decimal.Zero;
            var remainingOpenQty = openLots.Sum(lot => lot.RemainingQty);
            realizedTrades.Add(new RealizedTradeItem
            {
                SaleId = tradeEvent.Id,
                Ticker = ticker,
                SaleDate = tradeEvent.Date,
                Qty = tradeEvent.Qty,
                AvgBuyPrice = avgBuyPrice,
                BuyCost = Math.Round(matchedCost, 2, MidpointRounding.ToEven),
                SellPrice = tradeEvent.Price,
                SellProceeds = Math.Round(sellProceeds, 2, MidpointRounding.ToEven),
                RealizedPnL = Math.Round(realizedPnL, 2, MidpointRounding.ToEven),
                ReturnPercent = returnPercent,
                IsPositionClosed = remainingOpenQty <= decimal.Zero
            });
        }
        var openQty = openLots.Sum(lot => lot.RemainingQty);
        var rawOpenCostBasis = openLots.Sum(lot => lot.RemainingQty * lot.UnitPrice);
        var openCostBasis = Math.Round(rawOpenCostBasis, 2, MidpointRounding.ToEven);
        var openAvgPrice = openQty > decimal.Zero
            ? Math.Round(rawOpenCostBasis / openQty, 3, MidpointRounding.AwayFromZero)
            : decimal.Zero;
        var isClosed = purchases.Count > 0 && sales.Count > 0 && openQty <= decimal.Zero;
        return new TickerPositionResult(ticker, openQty, openAvgPrice, openCostBasis, isClosed, realizedTrades);
    }

    public static AssetsSummary BuildSummary(
        IReadOnlyCollection<AssetPurchase> allPurchases,
        IReadOnlyCollection<AssetSale> allSales,
        IEnumerable<AssetSummaryItem> activeAssetSummaries)
    {
        var result = new AssetsSummary();
        var totalPurchase = Math.Round(allPurchases.Sum(p => p.Qty * p.Price), 2, MidpointRounding.ToEven);
        var totalSell = Math.Round(allSales.Sum(s => s.Qty * s.Price), 2, MidpointRounding.ToEven);
        PopulateActiveHoldings(result, activeAssetSummaries);
        var realizedTrades = new List<RealizedTradeItem>();
        var tickerSummaries = new List<RealizedTickerSummary>();
        var closedPositionsCount = PopulateRealizedData(allPurchases, allSales, realizedTrades, tickerSummaries);
        foreach (var trade in realizedTrades.OrderByDescending(t => t.SaleDate).ThenBy(t => t.Ticker, StringComparer.OrdinalIgnoreCase))
        {
            result.RealizedTrades.Add(trade);
        }
        foreach (var tickerSummary in tickerSummaries.OrderByDescending(s => s.RealizedPnL).ThenBy(s => s.Ticker, StringComparer.OrdinalIgnoreCase))
        {
            result.RealizedTickerSummaries.Add(tickerSummary);
        }
        PopulateTimeline(result, allPurchases, allSales, realizedTrades);
        var realizedPnL = Math.Round(realizedTrades.Sum(t => t.RealizedPnL), 2, MidpointRounding.ToEven);
        var realizedCostBasis = realizedTrades.Sum(t => t.BuyCost);
        var realizedRoiPercent = realizedCostBasis > decimal.Zero
            ? Math.Round(realizedPnL / realizedCostBasis * 100m, 2, MidpointRounding.AwayFromZero)
            : decimal.Zero;
        var unrealizedPnL = result.UnrealizedPnL ?? decimal.Zero;
        var totalEarned = Math.Round(realizedPnL + unrealizedPnL, 2, MidpointRounding.ToEven);
        var totalRoiPercent = totalPurchase > decimal.Zero
            ? Math.Round(totalEarned / totalPurchase * 100m, 2, MidpointRounding.AwayFromZero)
            : decimal.Zero;
        result.TotalPurchase = totalPurchase;
        result.TotalSell = totalSell;
        result.RealizedPnL = realizedPnL;
        result.RealizedRoiPercent = realizedRoiPercent;
        result.TotalEarned = totalEarned;
        result.TotalRoiPercent = totalRoiPercent;
        result.TotalPnL = totalEarned;
        PopulateBestAndWorstTrades(result, realizedTrades);
        result.TradeStats = BuildTradeStatistics(allPurchases.Count, allSales.Count, result.Assets.Count, closedPositionsCount, totalPurchase, totalSell, realizedTrades);
        return result;
    }

    private static void PopulateActiveHoldings(AssetsSummary result, IEnumerable<AssetSummaryItem> activeAssetSummaries)
    {
        var items = activeAssetSummaries.OrderByDescending(s => s.Difference).ToList();
        var unrealizedPnL = decimal.Zero;
        var totalValue = decimal.Zero;
        var openCostBasis = decimal.Zero;
        AssetSummaryItem? best = null;
        AssetSummaryItem? worst = null;
        foreach (var summary in items)
        {
            unrealizedPnL += summary.Difference ?? decimal.Zero;
            totalValue += summary.CurrentValue ?? decimal.Zero;
            openCostBasis += summary.PurchaseTotal ?? decimal.Zero;
            best ??= summary;
            worst ??= summary;
            if (summary.Difference > best.Difference)
            {
                best = summary;
            }
            if (summary.Difference < worst.Difference)
            {
                worst = summary;
            }
            result.Assets.Add(summary);
        }
        var roundedTotalValue = Math.Round(totalValue, 2, MidpointRounding.ToEven);
        var roundedOpenCostBasis = Math.Round(openCostBasis, 2, MidpointRounding.ToEven);
        var roundedUnrealizedPnL = Math.Round(unrealizedPnL, 2, MidpointRounding.ToEven);
        var unrealizedRoiPercent = roundedOpenCostBasis > decimal.Zero
            ? Math.Round(roundedUnrealizedPnL / roundedOpenCostBasis * 100m, 2, MidpointRounding.AwayFromZero)
            : decimal.Zero;
        result.TotalValue = roundedTotalValue;
        result.OpenCostBasis = roundedOpenCostBasis;
        result.UnrealizedPnL = roundedUnrealizedPnL;
        result.UnrealizedRoiPercent = unrealizedRoiPercent;
        result.BestAsset = best?.Ticker;
        result.BestAssetPnL = best?.Difference.HasValue == true ? Math.Round(best.Difference.Value, 2, MidpointRounding.ToEven) : null;
        result.BestAssetReturnPercent = best?.ReturnPercent;
        result.WorstAsset = worst?.Ticker;
        result.WorstAssetPnL = worst?.Difference.HasValue == true ? Math.Round(worst.Difference.Value, 2, MidpointRounding.ToEven) : null;
        result.WorstAssetReturnPercent = worst?.ReturnPercent;
    }

    private static int PopulateRealizedData(
        IReadOnlyCollection<AssetPurchase> allPurchases,
        IReadOnlyCollection<AssetSale> allSales,
        List<RealizedTradeItem> realizedTrades,
        List<RealizedTickerSummary> tickerSummaries)
    {
        var purchasesByTicker = allPurchases
            .Where(p => !string.IsNullOrWhiteSpace(p.Ticker))
            .GroupBy(p => p.Ticker!.Trim().ToUpperInvariant(), StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.ToList(), StringComparer.OrdinalIgnoreCase);
        var salesByTicker = allSales
            .Where(s => !string.IsNullOrWhiteSpace(s.Ticker))
            .GroupBy(s => s.Ticker!.Trim().ToUpperInvariant(), StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.ToList(), StringComparer.OrdinalIgnoreCase);
        var allTickerKeys = purchasesByTicker.Keys
            .Union(salesByTicker.Keys, StringComparer.OrdinalIgnoreCase)
            .OrderBy(k => k, StringComparer.OrdinalIgnoreCase);
        var closedPositionsCount = 0;
        foreach (var ticker in allTickerKeys)
        {
            var tickerPurchases = purchasesByTicker.GetValueOrDefault(ticker) ?? [];
            var tickerSales = salesByTicker.GetValueOrDefault(ticker) ?? [];
            var position = ComputeTickerPosition(ticker, tickerPurchases, tickerSales);
            if (position.IsClosed)
            {
                closedPositionsCount++;
            }
            if (position.RealizedTrades.Count == 0)
            {
                continue;
            }
            realizedTrades.AddRange(position.RealizedTrades);
            var totalBuyCost = Math.Round(position.RealizedTrades.Sum(t => t.BuyCost), 2, MidpointRounding.ToEven);
            var totalSellProceeds = Math.Round(position.RealizedTrades.Sum(t => t.SellProceeds), 2, MidpointRounding.ToEven);
            var totalRealizedPnL = Math.Round(position.RealizedTrades.Sum(t => t.RealizedPnL), 2, MidpointRounding.ToEven);
            var returnPercent = totalBuyCost > decimal.Zero
                ? Math.Round(totalRealizedPnL / totalBuyCost * 100m, 2, MidpointRounding.AwayFromZero)
                : decimal.Zero;
            tickerSummaries.Add(new RealizedTickerSummary
            {
                Ticker = ticker,
                SalesCount = position.RealizedTrades.Count,
                TotalSoldQty = position.RealizedTrades.Sum(t => t.Qty),
                BuyCost = totalBuyCost,
                SellProceeds = totalSellProceeds,
                RealizedPnL = totalRealizedPnL,
                ReturnPercent = returnPercent,
                LastSaleDate = position.RealizedTrades.Max(t => t.SaleDate),
                IsClosed = position.OpenQty <= decimal.Zero
            });
        }
        return closedPositionsCount;
    }

    private static void PopulateTimeline(
        AssetsSummary result,
        IReadOnlyCollection<AssetPurchase> allPurchases,
        IReadOnlyCollection<AssetSale> allSales,
        IReadOnlyCollection<RealizedTradeItem> realizedTrades)
    {
        var purchasesByDate = allPurchases
            .GroupBy(p => p.Date.Date)
            .ToDictionary(g => g.Key, g => g.Sum(p => p.Qty * p.Price));
        var salesByDate = allSales
            .GroupBy(s => s.Date.Date)
            .ToDictionary(g => g.Key, g => g.Sum(s => s.Qty * s.Price));
        var realizedByDate = realizedTrades
            .GroupBy(t => t.SaleDate.Date)
            .ToDictionary(g => g.Key, g => g.Sum(t => t.RealizedPnL));
        var dates = purchasesByDate.Keys
            .Union(salesByDate.Keys)
            .Union(realizedByDate.Keys)
            .OrderBy(d => d)
            .ToList();
        var cumulativeInvested = decimal.Zero;
        var cumulativeSales = decimal.Zero;
        var cumulativeRealizedPnL = decimal.Zero;
        foreach (var date in dates)
        {
            cumulativeInvested += purchasesByDate.GetValueOrDefault(date);
            cumulativeSales += salesByDate.GetValueOrDefault(date);
            cumulativeRealizedPnL += realizedByDate.GetValueOrDefault(date);
            result.Timeline.Add(new PortfolioTimelinePoint
            {
                Date = date,
                CumulativeInvested = Math.Round(cumulativeInvested, 2, MidpointRounding.ToEven),
                CumulativeSales = Math.Round(cumulativeSales, 2, MidpointRounding.ToEven),
                CumulativeRealizedPnL = Math.Round(cumulativeRealizedPnL, 2, MidpointRounding.ToEven)
            });
        }
    }

    private static void PopulateBestAndWorstTrades(AssetsSummary result, IReadOnlyCollection<RealizedTradeItem> realizedTrades)
    {
        if (realizedTrades.Count == 0)
        {
            return;
        }
        result.BestTrade = realizedTrades
            .OrderByDescending(t => t.RealizedPnL)
            .ThenByDescending(t => t.ReturnPercent)
            .ThenByDescending(t => t.SaleDate)
            .First();
        result.WorstTrade = realizedTrades
            .OrderBy(t => t.RealizedPnL)
            .ThenBy(t => t.ReturnPercent)
            .ThenByDescending(t => t.SaleDate)
            .First();
    }

    private static TradeStatistics BuildTradeStatistics(
        int buyOrdersCount,
        int sellOrdersCount,
        int openPositionsCount,
        int closedPositionsCount,
        decimal totalPurchase,
        decimal totalSell,
        IReadOnlyCollection<RealizedTradeItem> realizedTrades)
    {
        var winningTrades = realizedTrades.Where(t => t.RealizedPnL > decimal.Zero).ToList();
        var losingTrades = realizedTrades.Where(t => t.RealizedPnL < decimal.Zero).ToList();
        var breakEvenTradesCount = realizedTrades.Count - winningTrades.Count - losingTrades.Count;
        decimal? winRatePercent = realizedTrades.Count > 0
            ? Math.Round((decimal)winningTrades.Count / realizedTrades.Count * 100m, 1, MidpointRounding.AwayFromZero)
            : null;
        decimal? averageGain = winningTrades.Count > 0
            ? Math.Round(winningTrades.Average(t => t.RealizedPnL), 2, MidpointRounding.ToEven)
            : null;
        decimal? averageLoss = losingTrades.Count > 0
            ? Math.Round(losingTrades.Average(t => t.RealizedPnL), 2, MidpointRounding.ToEven)
            : null;
        return new TradeStatistics
        {
            TotalTradesCount = buyOrdersCount + sellOrdersCount,
            BuyOrdersCount = buyOrdersCount,
            SellOrdersCount = sellOrdersCount,
            OpenPositionsCount = openPositionsCount,
            ClosedPositionsCount = closedPositionsCount,
            WinningTradesCount = winningTrades.Count,
            LosingTradesCount = losingTrades.Count,
            BreakEvenTradesCount = breakEvenTradesCount,
            WinRatePercent = winRatePercent,
            AverageGain = averageGain,
            AverageLoss = averageLoss,
            TotalCashDeployed = totalPurchase,
            TotalCashWithdrawn = totalSell,
            NetCashInvested = Math.Round(totalPurchase - totalSell, 2, MidpointRounding.ToEven)
        };
    }

    private static int CompareTradeEvents(TradeEvent left, TradeEvent right)
    {
        var dateDayComparison = left.Date.Date.CompareTo(right.Date.Date);
        if (dateDayComparison != 0)
        {
            return dateDayComparison;
        }
        var typeComparison = left.IsSale.CompareTo(right.IsSale);
        if (typeComparison != 0)
        {
            return typeComparison;
        }
        var exactDateComparison = left.Date.CompareTo(right.Date);
        return exactDateComparison != 0 ? exactDateComparison : left.Id.CompareTo(right.Id);
    }

    public sealed record TickerPositionResult(
        string Ticker,
        decimal OpenQty,
        decimal OpenAvgPrice,
        decimal OpenCostBasis,
        bool IsClosed,
        List<RealizedTradeItem> RealizedTrades);

    private sealed class BuyLot(decimal remainingQty, decimal unitPrice)
    {
        public decimal RemainingQty { get; set; } = remainingQty;

        public decimal UnitPrice { get; } = unitPrice;
    }

    private readonly record struct TradeEvent(Guid Id, DateTime Date, decimal Qty, decimal Price, bool IsSale);
}
