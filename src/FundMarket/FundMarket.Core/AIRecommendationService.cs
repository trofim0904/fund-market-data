using System.Globalization;
using System.Text.Json;
using FundMarket.Core.Models;

namespace FundMarket.Core;

public class AIRecommendationService(
    IStockService stockService,
    IAISettingsService settingsService,
    IAIProviderFactory providerFactory) : IAIRecommendationService
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        PropertyNameCaseInsensitive = true
    };

    public async Task<IEnumerable<AssetRecommendation>> GetAssetRecommendationAsync(decimal amountToInvest)
    {
        if (amountToInvest < decimal.Zero)
        {
            throw new InvalidOperationException(Messages.AmountToInvestNegative);
        }
        var settings = settingsService.Settings;
        ValidateSettings(settings);
        // Execute DbContext-backed calls sequentially to avoid concurrent DbContext access.
        var tickers = (await stockService.GetAllTickersAsync())
            .Where(ticker => ticker.IsIgnored != true)
            .ToList();
        var purchases = (await stockService.GetAllBuyOrders()).ToList();
        var sales = (await stockService.GetAllSellOrders()).ToList();
        var summary = await stockService.GetBoughtAssetsAsync();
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
        var payload = new
        {
            amountToInvest,
            riskTolerancePercent = settings.RiskTolerancePercent,
            tickers = tickers.Select(ticker => new
            {
                ticker.Name,
                ticker.ExpectedPercent,
                ticker.IsIgnored,
                CurrentPrice = prices.GetValueOrDefault(ticker.Name)
            }),
            purchases = purchases.Select(purchase => new
            {
                purchase.Id,
                purchase.Ticker,
                purchase.Qty,
                purchase.Price,
                purchase.Date
            }),
            sales = sales.Select(sale => new
            {
                sale.Id,
                sale.Ticker,
                sale.Qty,
                sale.Price,
                sale.Date
            }),
            portfolio = new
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
            }
        };
        var payloadJson = JsonSerializer.Serialize(payload, JsonOptions);
        var providerClient = providerFactory.GetClient(settings.Provider);
        var assistantMessage = await providerClient.GetRecommendationsAsync(settings, payloadJson);
        var ownedQuantities = summary.Assets
            .Where(asset => !string.IsNullOrWhiteSpace(asset.Ticker) && asset.Qty is > 0)
            .GroupBy(asset => asset.Ticker!.Trim(), StringComparer.OrdinalIgnoreCase)
            .ToDictionary(group => group.Key, group => group.Sum(a => a.Qty ?? decimal.Zero), StringComparer.OrdinalIgnoreCase);
        var recommendations = ParseRecommendations(
            assistantMessage,
            ownedQuantities,
            settings.RiskTolerancePercent);
        return recommendations;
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

    private static List<AssetRecommendation> ParseRecommendations(
        string content,
        Dictionary<string, decimal> ownedQuantities,
        decimal baseRiskTolerancePercent)
    {
        var json = ExtractJson(content);
        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;
        if (root.ValueKind != JsonValueKind.Object ||
            !TryGetPropertyIgnoreCase(root, "recommendations", out var items))
        {
            throw new InvalidOperationException(Messages.AIResponseMustBeObject);
        }
        if (items.ValueKind != JsonValueKind.Array)
        {
            throw new InvalidOperationException(Messages.AIResponseMustContainArray);
        }
        var result = new List<AssetRecommendation>();
        foreach (var item in items.EnumerateArray())
        {
            if (item.ValueKind != JsonValueKind.Object)
            {
                continue;
            }
            var rawTicker = GetString(item, "ticker").Trim();
            if (string.IsNullOrWhiteSpace(rawTicker))
            {
                continue;
            }
            var ticker = rawTicker.ToUpperInvariant();
            var action = NormalizeAction(GetString(item, "action", Constants.BuyAction));
            var qty = GetDecimal(item, "qty", decimal.One);
            if (qty <= decimal.Zero)
            {
                qty = decimal.One;
            }
            var isOwned = ownedQuantities.TryGetValue(ticker, out var ownedQty) && ownedQty > decimal.Zero;
            if (string.Equals(action, Constants.SellAction, StringComparison.OrdinalIgnoreCase))
            {
                if (!isOwned)
                {
                    continue;
                }
                qty = Math.Min(qty, ownedQty);
            }
            var newAsset = string.Equals(action, Constants.BuyAction, StringComparison.OrdinalIgnoreCase) && !isOwned;
            var aiRiskPercent = GetDecimal(item, "riskPercent", baseRiskTolerancePercent);
            var riskPercent = Math.Round(
                Math.Clamp(aiRiskPercent, Constants.MinRiskTolerancePercent, Constants.MaxRiskTolerancePercent),
                2,
                MidpointRounding.AwayFromZero);
            var reason = GetString(item, "reason", Messages.DefaultAIRecommendationReason).Trim();
            if (string.IsNullOrWhiteSpace(reason))
            {
                reason = Messages.DefaultAIRecommendationReason;
            }
            result.Add(new AssetRecommendation(ticker, reason, qty, action)
            {
                NewAsset = newAsset,
                RiskPercent = riskPercent
            });
        }
        return result;
    }

    private static string NormalizeAction(string action)
    {
        return string.Equals(action.Trim(), Constants.SellAction, StringComparison.OrdinalIgnoreCase)
            ? Constants.SellAction
            : Constants.BuyAction;
    }

    private static string ExtractJson(string content)
    {
        var trimmed = content.Trim();
        if (trimmed.StartsWith("```", StringComparison.Ordinal))
        {
            var firstNewLine = trimmed.IndexOf('\n');
            var lastFence = trimmed.LastIndexOf("```", StringComparison.Ordinal);
            if (firstNewLine >= 0 && lastFence > firstNewLine)
            {
                trimmed = trimmed[(firstNewLine + 1)..lastFence].Trim();
            }
        }
        var firstBrace = trimmed.IndexOf('{');
        var firstBracket = trimmed.IndexOf('[');
        var startIndex = firstBrace < 0
            ? firstBracket
            : firstBracket < 0
                ? firstBrace
                : Math.Min(firstBrace, firstBracket);
        if (startIndex > 0)
        {
            trimmed = trimmed[startIndex..];
        }
        var lastBrace = trimmed.LastIndexOf('}');
        var lastBracket = trimmed.LastIndexOf(']');
        var endIndex = Math.Max(lastBrace, lastBracket);
        if (endIndex >= 0 && endIndex < trimmed.Length - 1)
        {
            trimmed = trimmed[..(endIndex + 1)];
        }
        return trimmed;
    }

    private static bool TryGetPropertyIgnoreCase(JsonElement element, string propertyName, out JsonElement value)
    {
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
}
