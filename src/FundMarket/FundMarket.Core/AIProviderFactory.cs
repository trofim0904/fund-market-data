using FundMarket.Core.Models;

namespace FundMarket.Core;

public class AIProviderFactory(IEnumerable<IAIProviderClient> providerClients) : IAIProviderFactory
{
    private readonly Dictionary<string, IAIProviderClient> _providers = providerClients
        .ToDictionary(client => client.ProviderName, StringComparer.OrdinalIgnoreCase);

    public IAIProviderClient GetClient(string providerName)
    {
        if (string.IsNullOrWhiteSpace(providerName))
        {
            providerName = AIProviderNames.OpenAI;
        }
        if (_providers.TryGetValue(providerName, out var provider))
        {
            return provider;
        }
        throw new InvalidOperationException(Messages.AIProviderNotRegistered(providerName));
    }

    public IReadOnlyList<AIProviderDefinition> GetProviders()
    {
        return _providers.Values
            .OrderBy(client => client.ProviderName, StringComparer.OrdinalIgnoreCase)
            .Select(client => new AIProviderDefinition(client.ProviderName, client.SupportedModels))
            .ToList();
    }
}
