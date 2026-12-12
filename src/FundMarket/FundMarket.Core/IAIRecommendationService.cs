using FundMarket.Core.Models;

namespace FundMarket.Core;

public interface IAIRecommendationService
{
    Task<IEnumerable<AssetRecommendation>> GetAssetRecommendationAsync(decimal amountToInvest);

    Task<AIRecommendationResult> GetRecommendationPlanAsync(decimal amountToInvest);

    Task TestModelConnectionAsync();

    Task TestModelConnectionAsync(AIRecommendationSettings settings);
}
