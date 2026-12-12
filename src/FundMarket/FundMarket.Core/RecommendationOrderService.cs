using FundMarket.Core.Models;
using FundMarket.Reader.Logic;

namespace FundMarket.Core;

public class RecommendationOrderService(IStockService stockService, IAssetReader? assetReader = null) : IRecommendationOrderService
{
    public async Task<RecommendationOrderDraft> PrepareOrderDraftAsync(
        string ticker,
        string action,
        decimal qty,
        decimal? fallbackPrice = null)
    {
        if (string.IsNullOrWhiteSpace(ticker))
        {
            throw new InvalidOperationException(Messages.TickerRequired);
        }
        var normalizedTicker = ticker.Trim().ToUpperInvariant();
        var normalizedAction = NormalizeAction(action);
        var tickerExists = await TickerExistsAsync(normalizedTicker);
        var price = await ResolvePriceAsync(normalizedTicker, tickerExists, fallbackPrice);
        var normalizedQty = qty > decimal.Zero ? qty : decimal.One;
        return new RecommendationOrderDraft(normalizedTicker, normalizedAction, normalizedQty, price, DateTime.Now, tickerExists);
    }

    public async Task<RecommendationOrderResult> ExecuteOrderAsync(RecommendationOrderRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (string.IsNullOrWhiteSpace(request.Ticker))
        {
            throw new InvalidOperationException(Messages.TickerRequired);
        }
        if (!TryNormalizeStrictAction(request.Action, out var normalizedAction))
        {
            throw new InvalidOperationException(Messages.UnsupportedRecommendationAction);
        }
        if (request.Qty <= decimal.Zero)
        {
            throw new InvalidOperationException(Messages.QuantityMustBePositive);
        }
        if (request.Price < decimal.Zero)
        {
            throw new InvalidOperationException(Messages.PriceCannotBeNegative);
        }
        var normalizedTicker = request.Ticker.Trim().ToUpperInvariant();
        var tickerExists = await TickerExistsAsync(normalizedTicker);
        var tickerAdded = false;
        if (!tickerExists)
        {
            if (string.Equals(normalizedAction, Constants.BuyAction, StringComparison.Ordinal) && request.AddTickerIfMissing)
            {
                await stockService.AddTickerAsync(normalizedTicker);
                tickerAdded = true;
            }
            else
            {
                throw new InvalidOperationException(Messages.TickerNotFound);
            }
        }
        if (string.Equals(normalizedAction, Constants.BuyAction, StringComparison.Ordinal))
        {
            await stockService.BuyAssetAsync(normalizedTicker, request.Qty, request.Price, request.Date);
        }
        else
        {
            await stockService.SellAssetAsync(normalizedTicker, request.Qty, request.Price, request.Date);
        }
        return new RecommendationOrderResult(normalizedTicker, normalizedAction, request.Qty, request.Price, request.Date, tickerAdded);
    }

    private async Task<bool> TickerExistsAsync(string normalizedTicker)
    {
        var tickers = await stockService.GetAllTickersAsync();
        return tickers.Any(t => string.Equals(t.Name?.Trim(), normalizedTicker, StringComparison.OrdinalIgnoreCase));
    }

    private async Task<decimal> ResolvePriceAsync(string normalizedTicker, bool tickerExists, decimal? fallbackPrice)
    {
        if (tickerExists)
        {
            try
            {
                var currentPrice = await stockService.GetCurrentPriceAsync(normalizedTicker);
                if (currentPrice > decimal.Zero)
                {
                    return currentPrice;
                }
            }
            catch
            {
                // Fall back below if quote lookup fails.
            }
        }
        else if (assetReader != null)
        {
            try
            {
                var asset = await assetReader.GetAssetAsync(normalizedTicker);
                if (asset.CurrentPrice > decimal.Zero)
                {
                    return asset.CurrentPrice;
                }
            }
            catch
            {
                // Fall back below if quote lookup fails.
            }
        }
        return fallbackPrice is > 0 ? fallbackPrice.Value : decimal.Zero;
    }

    private static string NormalizeAction(string? action)
    {
        return string.Equals(action?.Trim(), Constants.SellAction, StringComparison.OrdinalIgnoreCase)
            ? Constants.SellAction
            : Constants.BuyAction;
    }

    private static bool TryNormalizeStrictAction(string? action, out string normalizedAction)
    {
        var trimmed = action?.Trim();
        if (string.Equals(trimmed, Constants.BuyAction, StringComparison.OrdinalIgnoreCase))
        {
            normalizedAction = Constants.BuyAction;
            return true;
        }
        if (string.Equals(trimmed, Constants.SellAction, StringComparison.OrdinalIgnoreCase))
        {
            normalizedAction = Constants.SellAction;
            return true;
        }
        normalizedAction = string.Empty;
        return false;
    }
}
