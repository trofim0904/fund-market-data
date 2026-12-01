namespace FundMarket.Reader.Logic;

public static class AssetPriceCacheExtensions
{
    /// <summary>
    /// Gets the fetch time of the oldest fresh cached price among the specified tickers,
    /// or <c>null</c> when none of them has a fresh cached price.
    /// </summary>
    public static DateTimeOffset? GetOldestUpdate(this IAssetPriceCache cache, IEnumerable<string?> tickers)
    {
        ArgumentNullException.ThrowIfNull(cache);
        ArgumentNullException.ThrowIfNull(tickers);
        return tickers
            .Where(t => !string.IsNullOrWhiteSpace(t))
            .Select(t => cache.GetLastUpdated(t!))
            .Where(t => t.HasValue)
            .Min();
    }
}
