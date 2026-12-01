using FundMarket.Core.Models;

namespace FundMarket.Core;

public interface IAIProviderFactory
{
    IAIProviderClient GetClient(string providerName);

    IReadOnlyList<AIProviderDefinition> GetProviders();
}

