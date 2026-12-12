using System.Globalization;
using System.Text.Json;
using FundMarket.Core.Models;
using FundMarket.Database.Models;
using FundMarket.Reader.Logic;

namespace FundMarket.Core;

public class AIRecommendationService(
    IStockService stockService,
    IAISettingsService settingsService,
    IAIProviderFactory providerFactory,
    IAssetReader? assetReader = null) : IAIRecommendationService
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        PropertyNameCaseInsensitive = true
    };

    public async Task<IEnumerable<AssetRecommendation>> GetAssetRecommendationAsync(decimal amountToInvest)
    {
        var result = await GetRecommendationPlanAsync(amountToInvest);
        return result.Recommendations;
    }

    public async Task<AIRecommendationResult> GetRecommendationPlanAsync(decimal amountToInvest)
    {
        if (amountToInvest < decimal.Zero)
        {
            throw new InvalidOperationException(Messages.AmountToInvestNegative);
        }
        var settings = settingsService.Settings;
        ValidateSettings(settings);
        var snapshot = await LoadPortfolioSnapshotAsync();
        var payloadJson = SerializePayload(amountToInvest, settings.RiskTolerancePercent, snapshot);
        var providerClient = providerFactory.GetClient(settings.Provider);
        var assistantMessage = await providerClient.GetRecommendationsAsync(settings, payloadJson);
        var ownedQuantities = BuildOwnedQuantities(snapshot.Summary);
        var parsed = ParseRecommendationResult(assistantMessage, ownedQuantities, snapshot.Prices, settings.RiskTolerancePercent);
        var enrichedRecommendations = await EnrichMissingPricesAsync(parsed.Recommendations);
        return new AIRecommendationResult(enrichedRecommendations, parsed.Plan);
    }

    public Task TestModelConnectionAsync()
    {
        return TestModelConnectionAsync(settingsService.Settings);
    }

    public async Task TestModelConnectionAsync(AIRecommendationSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        ValidateSettings(settings);
        var providerClient = providerFactory.GetClient(settings.Provider);
        await providerClient.TestConnectionAsync(settings);
    }

    private async Task<PortfolioSnapshot> LoadPortfolioSnapshotAsync()
    {
        // Execute DbContext-backed calls sequentially to avoid concurrent DbContext access.
        var tickers = (await stockService.GetAllTickersAsync())
            .Where(ticker => ticker.IsIgnored != true)
            .ToList();
        var purchases = (await stockService.GetAllBuyOrders()).ToList();
        var sales = (await stockService.GetAllSellOrders()).ToList();
        var summary = await stockService.GetBoughtAssetsAsync();
        var prices = await BuildCurrentPricesAsync(tickers, summary);
        return new PortfolioSnapshot(tickers, purchases, sales, summary, prices);
    }

    private async Task<Dictionary<string, decimal>> BuildCurrentPricesAsync(List<Ticker> tickers, AssetsSummary summary)
    {
        // Reuse prices already fetched in summary to avoid duplicate external API calls.
        var prices = new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase);
        foreach (var asset in summary.Assets)
        {
            if (!string.IsNullOrWhiteSpace(asset.Ticker) && asset.CurrentPrice.HasValue)
            {
                prices[asset.Ticker] = asset.CurrentPrice.Value;
            }
        }
        foreach (var ticker in tickers)
        {
            if (!string.IsNullOrWhiteSpace(ticker.Name) && !prices.ContainsKey(ticker.Name))
            {
                prices[ticker.Name] = await stockService.GetCurrentPriceAsync(ticker.Name);
            }
        }
        return prices;
    }

    private async Task<List<AssetRecommendation>> EnrichMissingPricesAsync(IReadOnlyList<AssetRecommendation> recommendations)
    {
        if (assetReader == null || recommendations.Count == 0)
        {
            return recommendations.ToList();
        }
        var enriched = new List<AssetRecommendation>(recommendations.Count);
        foreach (var recommendation in recommendations)
        {
            if (recommendation.CurrentPrice.HasValue)
            {
                enriched.Add(recommendation);
                continue;
            }
            var fetchedPrice = await TryFetchAssetPriceAsync(recommendation.Ticker);
            enriched.Add(fetchedPrice.HasValue
                ? CloneWithPrice(recommendation, fetchedPrice.Value)
                : recommendation);
        }
        return enriched;
    }

    private async Task<decimal?> TryFetchAssetPriceAsync(string ticker)
    {
        if (assetReader == null || string.IsNullOrWhiteSpace(ticker))
        {
            return null;
        }
        try
        {
            var asset = await assetReader.GetAssetAsync(ticker);
            return asset.CurrentPrice > decimal.Zero ? asset.CurrentPrice : null;
        }
        catch
        {
            return null;
        }
    }

    private static AssetRecommendation CloneWithPrice(AssetRecommendation source, decimal price)
    {
        return new AssetRecommendation(source.Ticker, source.Reason, source.Qty, source.Action)
        {
            NewAsset = source.NewAsset,
            RiskPercent = source.RiskPercent,
            Horizon = source.Horizon,
            NextStep = source.NextStep,
            CurrentPrice = price
        };
    }

    private static string SerializePayload(
        decimal amountToInvest,
        decimal riskTolerancePercent,
        PortfolioSnapshot snapshot)
    {
        var payload = new
        {
            amountToInvest,
            riskTolerancePercent,
            tickers = snapshot.Tickers.Select(ticker => new
            {
                ticker.Name,
                ticker.ExpectedPercent,
                ticker.IsIgnored,
                CurrentPrice = snapshot.Prices.GetValueOrDefault(ticker.Name)
            }),
            purchases = snapshot.Purchases.Select(purchase => new
            {
                purchase.Id,
                purchase.Ticker,
                purchase.Qty,
                purchase.Price,
                purchase.Date
            }),
            sales = snapshot.Sales.Select(sale => new
            {
                sale.Id,
                sale.Ticker,
                sale.Qty,
                sale.Price,
                sale.Date
            }),
            portfolio = BuildPortfolioPayload(snapshot.Summary)
        };
        return JsonSerializer.Serialize(payload, JsonOptions);
    }

    private static object BuildPortfolioPayload(AssetsSummary summary)
    {
        return new
        {
            summary.TotalValue,
            summary.TotalPnL,
            summary.BestAsset,
            summary.WorstAsset,
            Assets = summary.Assets.Select(asset => new
            {
                asset.Ticker,
                asset.Qty,
                asset.AvgPrice,
                asset.PurchaseTotal,
                asset.CurrentPrice,
                asset.CurrentValue,
                asset.Difference,
                asset.Percent,
                asset.ExpectedPercent
            })
        };
    }

    private static Dictionary<string, decimal> BuildOwnedQuantities(AssetsSummary summary)
    {
        return summary.Assets
            .Where(asset => !string.IsNullOrWhiteSpace(asset.Ticker) && asset.Qty is > 0)
            .GroupBy(asset => asset.Ticker!.Trim(), StringComparer.OrdinalIgnoreCase)
            .ToDictionary(
                group => group.Key,
                group => group.Sum(a => a.Qty ?? decimal.Zero),
                StringComparer.OrdinalIgnoreCase);
    }

    private static void ValidateSettings(AIRecommendationSettings settings)
    {
        if (string.IsNullOrWhiteSpace(settings.Provider))
        {
            throw new InvalidOperationException(Messages.AIProviderNotConfigured);
        }
        if (string.IsNullOrWhiteSpace(settings.Model))
        {
            throw new InvalidOperationException(Messages.AIModelNotConfigured);
        }
        if (string.IsNullOrWhiteSpace(settings.ApiKey))
        {
            throw new InvalidOperationException(Messages.AIApiKeyNotConfigured);
        }
        if (settings.RiskTolerancePercent is < Constants.MinRiskTolerancePercent or > Constants.MaxRiskTolerancePercent)
        {
            throw new InvalidOperationException(Messages.RiskToleranceOutOfRange);
        }
    }

    private static AIRecommendationResult ParseRecommendationResult(
        string content,
        Dictionary<string, decimal> ownedQuantities,
        Dictionary<string, decimal> knownPrices,
        decimal baseRiskTolerancePercent)
    {
        var json = ExtractJson(content);
        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;
        var items = GetRecommendationItems(root);
        var result = new List<AssetRecommendation>();
        foreach (var item in items.EnumerateArray())
        {
            var recommendation = TryParseRecommendation(item, ownedQuantities, knownPrices, baseRiskTolerancePercent);
            if (recommendation != null)
            {
                result.Add(recommendation);
            }
        }
        var plan = ParsePlan(root);
        return new AIRecommendationResult(result, plan);
    }

    private static JsonElement GetRecommendationItems(JsonElement root)
    {
        if (root.ValueKind != JsonValueKind.Object ||
            !TryGetPropertyIgnoreCase(root, "recommendations", out var items))
        {
            throw new InvalidOperationException(Messages.AIResponseMustBeObject);
        }
        if (items.ValueKind != JsonValueKind.Array)
        {
            throw new InvalidOperationException(Messages.AIResponseMustContainArray);
        }
        return items;
    }

    private static AssetRecommendation? TryParseRecommendation(
        JsonElement item,
        Dictionary<string, decimal> ownedQuantities,
        Dictionary<string, decimal> knownPrices,
        decimal baseRiskTolerancePercent)
    {
        if (item.ValueKind != JsonValueKind.Object)
        {
            return null;
        }
        var rawTicker = GetString(item, "ticker").Trim();
        if (string.IsNullOrWhiteSpace(rawTicker))
        {
            return null;
        }
        var ticker = rawTicker.ToUpperInvariant();
        var action = NormalizeAction(GetString(item, "action", Constants.BuyAction));
        var isOwned = ownedQuantities.TryGetValue(ticker, out var ownedQty) && ownedQty > decimal.Zero;
        var qty = ResolveQuantity(item, action, isOwned, ownedQty);
        if (qty == null)
        {
            return null;
        }
        var newAsset = string.Equals(action, Constants.BuyAction, StringComparison.OrdinalIgnoreCase) && !isOwned;
        var riskPercent = NormalizeRiskPercent(GetDecimal(item, "riskPercent", baseRiskTolerancePercent));
        var rawReason = GetFirstNonEmptyString(item, "reason", "thesis");
        var reason = NormalizeReason(rawReason);
        var horizon = NormalizeHorizon(GetFirstNonEmptyString(item, "horizon", "timeHorizon", "timeframe"));
        var nextStep = NormalizeOptionalText(GetFirstNonEmptyString(item, "nextStep", "next_step", "allocationNote", "executionNote"));
        var currentPrice = knownPrices.TryGetValue(ticker, out var price) && price > decimal.Zero ? price : (decimal?)null;
        return new AssetRecommendation(ticker, reason, qty.Value, action)
        {
            NewAsset = newAsset,
            RiskPercent = riskPercent,
            Horizon = horizon,
            NextStep = nextStep,
            CurrentPrice = currentPrice
        };
    }

    private static AIInvestmentPlan ParsePlan(JsonElement root)
    {
        var source = TryGetPropertyIgnoreCase(root, "plan", out var planElement) &&
                     planElement.ValueKind == JsonValueKind.Object
            ? planElement
            : root;
        return new AIInvestmentPlan
        {
            PortfolioAssessment = GetFirstNonEmptyString(source, "portfolioAssessment", "portfolio_assessment", "summary", "overview").Trim(),
            ShortTermIdeas = GetStringList(source, "shortTermIdeas", "short_term_ideas", "shortTerm"),
            MidTermIdeas = GetStringList(source, "midTermIdeas", "mid_term_ideas", "midTerm"),
            LongTermIdeas = GetStringList(source, "longTermIdeas", "long_term_ideas", "longTerm"),
            NextSteps = GetStringList(source, "nextSteps", "next_steps", "actionableNextSteps"),
            KeyRisks = GetStringList(source, "keyRisks", "key_risks", "risks")
        };
    }

    private static decimal? ResolveQuantity(JsonElement item, string action, bool isOwned, decimal ownedQty)
    {
        var qty = GetDecimal(item, "qty", decimal.One);
        if (qty <= decimal.Zero)
        {
            qty = decimal.One;
        }
        if (!string.Equals(action, Constants.SellAction, StringComparison.OrdinalIgnoreCase))
        {
            return qty;
        }
        return isOwned ? Math.Min(qty, ownedQty) : null;
    }

    private static decimal NormalizeRiskPercent(decimal aiRiskPercent)
    {
        var clamped = Math.Clamp(aiRiskPercent, Constants.MinRiskTolerancePercent, Constants.MaxRiskTolerancePercent);
        return Math.Round(clamped, 2, MidpointRounding.AwayFromZero);
    }

    private static string NormalizeReason(string rawReason)
    {
        var trimmed = rawReason.Trim();
        return string.IsNullOrWhiteSpace(trimmed) ? Messages.DefaultAIRecommendationReason : trimmed;
    }

    private static string? NormalizeOptionalText(string rawText)
    {
        var trimmed = rawText.Trim();
        return string.IsNullOrWhiteSpace(trimmed) ? null : trimmed;
    }

    private static string? NormalizeHorizon(string rawHorizon)
    {
        var normalized = rawHorizon.Trim().ToLowerInvariant();
        return normalized switch
        {
            "short" or "short-term" or "short term" or "short_term" or "s" => Constants.ShortTermHorizon,
            "mid" or "medium" or "mid-term" or "medium-term" or "mid term" or "medium term" or "mid_term" or "m" => Constants.MidTermHorizon,
            "long" or "long-term" or "long term" or "long_term" or "l" => Constants.LongTermHorizon,
            _ => null
        };
    }

    private static string NormalizeAction(string action)
    {
        return string.Equals(action.Trim(), Constants.SellAction, StringComparison.OrdinalIgnoreCase)
            ? Constants.SellAction
            : Constants.BuyAction;
    }

    private static string ExtractJson(string content)
    {
        var trimmed = StripMarkdownCodeFence(content.Trim());
        var startIndex = FindJsonStartIndex(trimmed);
        if (startIndex > 0)
        {
            trimmed = trimmed[startIndex..];
        }
        var endIndex = Math.Max(trimmed.LastIndexOf('}'), trimmed.LastIndexOf(']'));
        if (endIndex >= 0 && endIndex < trimmed.Length - 1)
        {
            trimmed = trimmed[..(endIndex + 1)];
        }
        return trimmed;
    }

    private static string StripMarkdownCodeFence(string trimmed)
    {
        if (!trimmed.StartsWith("```", StringComparison.Ordinal))
        {
            return trimmed;
        }
        var firstNewLine = trimmed.IndexOf('\n');
        var lastFence = trimmed.LastIndexOf("```", StringComparison.Ordinal);
        return firstNewLine >= 0 && lastFence > firstNewLine
            ? trimmed[(firstNewLine + 1)..lastFence].Trim()
            : trimmed;
    }

    private static int FindJsonStartIndex(string value)
    {
        var firstBrace = value.IndexOf('{');
        var firstBracket = value.IndexOf('[');
        return firstBrace < 0
            ? firstBracket
            : firstBracket < 0
                ? firstBrace
                : Math.Min(firstBrace, firstBracket);
    }

    private static bool TryGetPropertyIgnoreCase(JsonElement element, string propertyName, out JsonElement value)
    {
        if (element.ValueKind != JsonValueKind.Object)
        {
            value = default;
            return false;
        }
        if (element.TryGetProperty(propertyName, out value))
        {
            return true;
        }
        foreach (var property in element.EnumerateObject())
        {
            if (string.Equals(property.Name, propertyName, StringComparison.OrdinalIgnoreCase))
            {
                value = property.Value;
                return true;
            }
        }
        value = default;
        return false;
    }

    private static string GetString(JsonElement element, string propertyName, string defaultValue = "")
    {
        return TryGetPropertyIgnoreCase(element, propertyName, out var property) &&
               property.ValueKind == JsonValueKind.String
            ? property.GetString() ?? defaultValue
            : defaultValue;
    }

    private static string GetFirstNonEmptyString(JsonElement element, params string[] propertyNames)
    {
        foreach (var propertyName in propertyNames)
        {
            var value = GetString(element, propertyName);
            if (!string.IsNullOrWhiteSpace(value))
            {
                return value;
            }
        }
        return string.Empty;
    }

    private static IReadOnlyList<string> GetStringList(JsonElement source, params string[] propertyNames)
    {
        foreach (var propertyName in propertyNames)
        {
            if (!TryGetPropertyIgnoreCase(source, propertyName, out var property))
            {
                continue;
            }
            if (property.ValueKind == JsonValueKind.Array)
            {
                var items = new List<string>();
                foreach (var element in property.EnumerateArray())
                {
                    var text = ExtractListItemText(element);
                    if (!string.IsNullOrWhiteSpace(text))
                    {
                        items.Add(text);
                    }
                }
                return items;
            }
            if (property.ValueKind == JsonValueKind.String)
            {
                var single = property.GetString()?.Trim();
                return string.IsNullOrWhiteSpace(single) ? [] : [single];
            }
        }
        return [];
    }

    private static string? ExtractListItemText(JsonElement element)
    {
        if (element.ValueKind == JsonValueKind.String)
        {
            var value = element.GetString()?.Trim();
            return string.IsNullOrWhiteSpace(value) ? null : value;
        }
        if (element.ValueKind != JsonValueKind.Object)
        {
            return null;
        }
        var title = GetFirstNonEmptyString(element, "title", "heading").Trim();
        var detail = GetFirstNonEmptyString(element, "detail", "description", "summary", "idea", "text").Trim();
        if (!string.IsNullOrWhiteSpace(title) && !string.IsNullOrWhiteSpace(detail))
        {
            return $"{title}: {detail}";
        }
        return !string.IsNullOrWhiteSpace(title) ? title : string.IsNullOrWhiteSpace(detail) ? null : detail;
    }

    private static decimal GetDecimal(JsonElement element, string propertyName, decimal defaultValue)
    {
        if (!TryGetPropertyIgnoreCase(element, propertyName, out var property))
        {
            return defaultValue;
        }
        return property.ValueKind switch
        {
            JsonValueKind.Number when property.TryGetDecimal(out var value) => value,
            JsonValueKind.String when decimal.TryParse(
                property.GetString(),
                NumberStyles.Number,
                CultureInfo.InvariantCulture,
                out var parsed) => parsed,
            _ => defaultValue
        };
    }

    private sealed record PortfolioSnapshot(
        List<Ticker> Tickers,
        List<AssetPurchase> Purchases,
        List<AssetSale> Sales,
        AssetsSummary Summary,
        Dictionary<string, decimal> Prices);
}
