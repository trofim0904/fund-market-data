using FundMarket.Core.Models;

namespace FundMarket.Core;

public interface IAIProviderClient
{
    string ProviderName { get; }

    IReadOnlyList<string> SupportedModels { get; }

    Task<string> GetRecommendationsAsync(AIRecommendationSettings settings, string payloadJson);

    Task TestConnectionAsync(AIRecommendationSettings settings);
}

