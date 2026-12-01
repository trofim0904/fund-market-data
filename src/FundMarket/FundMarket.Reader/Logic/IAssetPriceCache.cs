namespace FundMarket.Reader.Logic;

/// <summary>
/// Controls and inspects the in-memory cache of asset prices.
/// </summary>
public interface IAssetPriceCache
{
    /// <summary>
    /// Gets how long a cached price is considered fresh. <see cref="TimeSpan.Zero"/> disables caching.
    /// </summary>
    TimeSpan TimeToLive { get; }

    /// <summary>
    /// Gets the time when the cached price for the specified ticker was fetched,
    /// or <c>null</c> when there is no fresh cached price for it.
    /// </summary>
    DateTimeOffset? GetLastUpdated(string ticker);

    /// <summary>
    /// Removes the cached price for the specified ticker so the next lookup fetches a live price.
    /// </summary>
    void Invalidate(string ticker);

    /// <summary>
    /// Removes all cached prices so subsequent lookups fetch live prices.
    /// </summary>
    void Clear();
}
