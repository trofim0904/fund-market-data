using FundMarket.Core.Models;

namespace FundMarket.Core;

public interface IRecommendationOrderService
{
    Task<RecommendationOrderDraft> PrepareOrderDraftAsync(string ticker, string action, decimal qty, decimal? fallbackPrice = null);

    Task<RecommendationOrderResult> ExecuteOrderAsync(RecommendationOrderRequest request);
}
