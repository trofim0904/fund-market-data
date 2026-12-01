using FundMarket.Core.Models;

namespace FundMarket.Core;

public interface IAISettingsService
{
    AIRecommendationSettings Settings { get; }

    Task LoadAsync();

    Task SaveAsync();
}

