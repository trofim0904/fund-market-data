namespace FundMarket.Core.Models;

public class PortfolioTimelinePoint
{
    public DateTime Date { get; init; }

    public decimal CumulativeInvested { get; init; }

    public decimal CumulativeSales { get; init; }

    public decimal CumulativeRealizedPnL { get; init; }

    public decimal NetCashDeployed => CumulativeInvested - CumulativeSales;
}
