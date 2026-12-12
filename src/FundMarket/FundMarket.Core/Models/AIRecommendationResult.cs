namespace FundMarket.Core.Models;

public class AIRecommendationResult(
    IReadOnlyList<AssetRecommendation> recommendations,
    AIInvestmentPlan? plan = null)
{
    public IReadOnlyList<AssetRecommendation> Recommendations { get; } = recommendations;

    public AIInvestmentPlan Plan { get; } = plan ?? new AIInvestmentPlan();
}
