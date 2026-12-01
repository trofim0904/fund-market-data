namespace FundMarket.Core.Models;

public class AssetsSummary
{
    // ReSharper disable once CollectionNeverQueried.Global
    public List<AssetSummaryItem> Assets { get; } = [];

    public List<RealizedTradeItem> RealizedTrades { get; } = [];

    public List<RealizedTickerSummary> RealizedTickerSummaries { get; } = [];

    public List<PortfolioTimelinePoint> Timeline { get; } = [];

    public TradeStatistics TradeStats { get; set; } = new();

    public decimal? TotalValue { get; set; }

    public decimal? OpenCostBasis { get; set; }

    public decimal? TotalPurchase { get; set; }

    public decimal? TotalSell { get; set; }

    public decimal? UnrealizedPnL { get; set; }

    public decimal? UnrealizedRoiPercent { get; set; }

    public decimal? RealizedPnL { get; set; }

    public decimal? RealizedRoiPercent { get; set; }

    public decimal? TotalEarned { get; set; }

    public decimal? TotalRoiPercent { get; set; }

    public decimal? TotalPnL { get; set; }

    public string? BestAsset { get; set; }

    public decimal? BestAssetPnL { get; set; }

    public decimal? BestAssetReturnPercent { get; set; }

    public string? WorstAsset { get; set; }

    public decimal? WorstAssetPnL { get; set; }

    public decimal? WorstAssetReturnPercent { get; set; }

    public RealizedTradeItem? BestTrade { get; set; }

    public RealizedTradeItem? WorstTrade { get; set; }
}
