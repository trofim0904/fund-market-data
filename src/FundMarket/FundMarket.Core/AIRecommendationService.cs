using System.Globalization;
using System.Text.Json;
using FundMarket.Core.Models;
using FundMarket.Database.Models;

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
        var snapshot = await LoadPortfolioSnapshotAsync();
        var payloadJson = SerializePayload(amountToInvest, settings.RiskTolerancePercent, snapshot);
        var providerClient = providerFactory.GetClient(settings.Provider);
        var assistantMessage = await providerClient.GetRecommendationsAsync(settings, payloadJson);
        var ownedQuantities = BuildOwnedQuantities(snapshot.Summary);
        return ParseRecommendations(assistantMessage, ownedQuantities, settings.RiskTolerancePercent);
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

    private static List<AssetRecommendation> ParseRecommendations(
        string content,
        Dictionary<string, decimal> ownedQuantities,
        decimal baseRiskTolerancePercent)
    {
        var json = ExtractJson(content);
        using var document = JsonDocument.Parse(json);
        var items = GetRecommendationItems(document.RootElement);
        var result = new List<AssetRecommendation>();
        foreach (var item in items.EnumerateArray())
        {
            var recommendation = TryParseRecommendation(item, ownedQuantities, baseRiskTolerancePercent);
            if (recommendation != null)
            {
                result.Add(recommendation);
            }
        }
        return result;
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
        var reason = NormalizeReason(GetString(item, "reason", Messages.DefaultAIRecommendationReason));
        return new AssetRecommendation(ticker, reason, qty.Value, action)
        {
            NewAsset = newAsset,
            RiskPercent = riskPercent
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

    private sealed record PortfolioSnapshot(
        List<Ticker> Tickers,
        List<AssetPurchase> Purchases,
        List<AssetSale> Sales,
        AssetsSummary Summary,
        Dictionary<string, decimal> Prices);
}
