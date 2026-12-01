using System.Collections.Concurrent;
using FundMarket.Reader.Model;

namespace FundMarket.Reader.Logic;

/// <summary>
/// Decorates an <see cref="IAssetReader"/> with a thread-safe in-memory TTL cache of prices
/// and single-flight deduplication of concurrent upstream requests for the same ticker.
/// Only successful responses with a positive price are cached.
/// </summary>
public sealed class CachedAssetReader : IAssetReader, IAssetPriceCache
{
    private readonly IAssetReader _inner;
    private readonly TimeProvider _timeProvider;
    private readonly Lock _sync = new();
    private readonly ConcurrentDictionary<string, CacheEntry> _entries = new(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<string, Lazy<Task<Asset>>> _inFlight = new(StringComparer.Ordinal);

    public CachedAssetReader(IAssetReader inner, TimeSpan timeToLive, TimeProvider? timeProvider = null)
    {
        ArgumentNullException.ThrowIfNull(inner);
        ArgumentOutOfRangeException.ThrowIfLessThan(timeToLive, TimeSpan.Zero);
        _inner = inner;
        TimeToLive = timeToLive;
        _timeProvider = timeProvider ?? TimeProvider.System;
    }

    public TimeSpan TimeToLive { get; }

    public async Task<Asset> GetAssetAsync(string ticker)
    {
        var key = NormalizeTicker(ticker);
        if (TryGetFreshEntry(key, out var entry))
        {
            return new Asset(ticker, entry.Price);
        }
        var request = _inFlight.GetOrAdd(key, CreateRequest);
        var asset = await request.Value;
        return new Asset(ticker, asset.CurrentPrice);
    }

    public async Task<IEnumerable<Asset>> GetAssetsAsync(IEnumerable<string> tickers)
    {
        ArgumentNullException.ThrowIfNull(tickers);
        return await Task.WhenAll(tickers.Select(GetAssetAsync));
    }

    public DateTimeOffset? GetLastUpdated(string ticker)
    {
        return TryGetFreshEntry(NormalizeTicker(ticker), out var entry) ? entry.FetchedAt : null;
    }

    public void Invalidate(string ticker)
    {
        var key = NormalizeTicker(ticker);
        lock (_sync)
        {
            _entries.TryRemove(key, out _);
            _inFlight.TryRemove(key, out _);
        }
    }

    public void Clear()
    {
        lock (_sync)
        {
            _entries.Clear();
            _inFlight.Clear();
        }
    }

    private Lazy<Task<Asset>> CreateRequest(string key)
    {
        Lazy<Task<Asset>>? request = null;
        request = new Lazy<Task<Asset>>(() => FetchAndCacheAsync(key, request!), LazyThreadSafetyMode.ExecutionAndPublication);
        return request;
    }

    private async Task<Asset> FetchAndCacheAsync(string key, Lazy<Task<Asset>> request)
    {
        try
        {
            if (TryGetFreshEntry(key, out var entry))
            {
                return new Asset(key, entry.Price);
            }
            var asset = await _inner.GetAssetAsync(key);
            if (asset.CurrentPrice > decimal.Zero && TimeToLive > TimeSpan.Zero)
            {
                lock (_sync)
                {
                    // Skip caching when the request was invalidated or cleared while it was in flight.
                    if (_inFlight.TryGetValue(key, out var current) && ReferenceEquals(current, request))
                    {
                        _entries[key] = new CacheEntry(asset.CurrentPrice, _timeProvider.GetUtcNow());
                    }
                }
            }
            return asset;
        }
        finally
        {
            _inFlight.TryRemove(new KeyValuePair<string, Lazy<Task<Asset>>>(key, request));
        }
    }

    private bool TryGetFreshEntry(string key, out CacheEntry entry)
    {
        if (!_entries.TryGetValue(key, out entry))
        {
            return false;
        }
        if (_timeProvider.GetUtcNow() - entry.FetchedAt < TimeToLive)
        {
            return true;
        }
        _entries.TryRemove(new KeyValuePair<string, CacheEntry>(key, entry));
        return false;
    }

    private static string NormalizeTicker(string ticker)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(ticker);
        return ticker.Trim().ToUpperInvariant();
    }

    private readonly record struct CacheEntry(decimal Price, DateTimeOffset FetchedAt);
}
