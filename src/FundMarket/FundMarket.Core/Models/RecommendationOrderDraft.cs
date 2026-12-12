namespace FundMarket.Core.Models;

public sealed record RecommendationOrderDraft(
    string Ticker,
    string Action,
    decimal Qty,
    decimal Price,
    DateTime Date,
    bool TickerExists);
