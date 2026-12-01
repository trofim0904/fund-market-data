namespace FundMarket.Core.Models;

public class RealizedTradeItem
{
    public Guid SaleId { get; init; }

    public string Ticker { get; init; } = string.Empty;

    public DateTime SaleDate { get; init; }

    public decimal Qty { get; init; }

    public decimal AvgBuyPrice { get; init; }

    public decimal BuyCost { get; init; }

    public decimal SellPrice { get; init; }

    public decimal SellProceeds { get; init; }

    public decimal RealizedPnL { get; init; }

    public decimal ReturnPercent { get; init; }

    public bool IsPositionClosed { get; init; }

    public string StatusLabel => IsPositionClosed ? "CLOSED" : "PARTIAL";
}
