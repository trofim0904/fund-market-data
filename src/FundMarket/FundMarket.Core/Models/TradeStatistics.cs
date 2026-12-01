namespace FundMarket.Core.Models;

public class TradeStatistics
{
    public int TotalTradesCount { get; init; }

    public int BuyOrdersCount { get; init; }

    public int SellOrdersCount { get; init; }

    public int OpenPositionsCount { get; init; }

    public int ClosedPositionsCount { get; init; }

    public int WinningTradesCount { get; init; }

    public int LosingTradesCount { get; init; }

    public int BreakEvenTradesCount { get; init; }

    public decimal? WinRatePercent { get; init; }

    public decimal? AverageGain { get; init; }

    public decimal? AverageLoss { get; init; }

    public decimal TotalCashDeployed { get; init; }

    public decimal TotalCashWithdrawn { get; init; }

    public decimal NetCashInvested { get; init; }
}
