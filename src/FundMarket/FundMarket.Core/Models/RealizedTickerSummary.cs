namespace FundMarket.Core.Models;

public class RealizedTickerSummary
{
    public string Ticker { get; init; } = string.Empty;

    public int SalesCount { get; init; }

    public decimal TotalSoldQty { get; init; }

    public decimal BuyCost { get; init; }

    public decimal SellProceeds { get; init; }

    public decimal RealizedPnL { get; init; }

    public decimal ReturnPercent { get; init; }

    public DateTime LastSaleDate { get; init; }

    public bool IsClosed { get; init; }

    public string StatusLabel => IsClosed ? "CLOSED" : "OPEN";
}
