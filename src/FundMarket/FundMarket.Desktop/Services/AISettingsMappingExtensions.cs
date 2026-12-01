using FundMarket.Core;
using FundMarket.Core.Models;
using FundMarket.Database.Models;

namespace FundMarket.Desktop.Services;

internal static class AISettingsMappingExtensions
{
    public static AIRecommendationSettings ToModel(this AISettings entity)
    {
        return new AIRecommendationSettings
        {
            Provider = string.IsNullOrWhiteSpace(entity.Provider) ? AIProviderNames.OpenAI : entity.Provider.Trim(),
            ApiKey = entity.ApiKey,
            Model = entity.Model,
            RiskTolerancePercent = entity.RiskTolerancePercent
        };
    }

    public static AISettings FromModel(AIRecommendationSettings settings)
    {
        return new AISettings
        {
            Id = Constants.AISettingsSingletonId,
            Provider = string.IsNullOrWhiteSpace(settings.Provider) ? AIProviderNames.OpenAI : settings.Provider.Trim(),
            ApiKey = settings.ApiKey.Trim(),
            Model = settings.Model.Trim(),
            RiskTolerancePercent = settings.RiskTolerancePercent
        };
    }

    public static void Apply(this AISettings entity, AIRecommendationSettings settings)
    {
        entity.Provider = string.IsNullOrWhiteSpace(settings.Provider) ? AIProviderNames.OpenAI : settings.Provider.Trim();
        entity.ApiKey = settings.ApiKey.Trim();
        entity.Model = settings.Model.Trim();
        entity.RiskTolerancePercent = settings.RiskTolerancePercent;
    }
}
