namespace FundMarket.Core.Models;

public class AIRecommendationSettings
{
    public string Provider { get; set; } = AIProviderNames.OpenAI;

    public string ApiKey { get; set; } = string.Empty;

    public string Model { get; set; } = Constants.DefaultAIModel;

    public decimal RiskTolerancePercent { get; set; } = Constants.DefaultRiskTolerancePercent;
}
