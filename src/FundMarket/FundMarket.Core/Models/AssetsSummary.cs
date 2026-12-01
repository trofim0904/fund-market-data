namespace FundMarket.Core.Models;

public class AssetsSummary
{
    // ReSharper disable once CollectionNeverQueried.Global
    public List<AssetSummaryItem> Assets { get; } = [];
    
    public decimal? TotalValue { get; set; }

    public decimal? TotalPurchase { get; set; }

    public decimal? TotalSell { get; set; }

    public decimal? TotalPnL { get; set; }
    
    public string? BestAsset { get; set; } 
    
    public string? WorstAsset { get; set; }
}