namespace FundMarket.Core.Models;

public sealed record RecommendationOrderResult(
    string Ticker,
    string Action,
    decimal Qty,
    decimal Price,
    DateTime Date,
    bool TickerAdded);
