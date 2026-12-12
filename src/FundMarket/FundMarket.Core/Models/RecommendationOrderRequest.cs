namespace FundMarket.Core.Models;

public sealed record RecommendationOrderRequest(
    string Ticker,
    string Action,
    decimal Qty,
    decimal Price,
    DateTime Date,
    bool AddTickerIfMissing);
