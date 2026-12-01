namespace FundMarket.Core.Models;

public sealed record AIProviderDefinition(string Name, IReadOnlyList<string> Models);

