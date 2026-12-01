using FundMarket.Reader.Logic;
using FundMarket.Reader.Model;

namespace FundMarket.Reader.Tests;

public class CachedAssetReaderTests
{
    private static readonly TimeSpan Ttl = TimeSpan.FromMinutes(3);
    private readonly FakeAssetReader _inner = new();
    private readonly ManualTimeProvider _time = new(new DateTimeOffset(2026, 12, 1, 12, 0, 0, TimeSpan.Zero));

    private CachedAssetReader CreateReader(TimeSpan? ttl = null)
    {
        return new CachedAssetReader(_inner, ttl ?? Ttl, _time);
    }

    [Fact]
    public async Task RepeatedLookupsWithinTtl_AreServedFromCache()
    {
        var reader = CreateReader();
        var first = await reader.GetAssetAsync("AAPL");
        _time.Advance(Ttl - TimeSpan.FromSeconds(1));
        var second = await reader.GetAssetAsync("AAPL");
        Assert.Equal(1, _inner.CallsFor("AAPL"));
        Assert.Equal(100m, first.CurrentPrice);
        Assert.Equal(100m, second.CurrentPrice);
    }

    [Fact]
    public async Task Lookups_AreNormalizedPerTicker_AndKeepRequestedTicker()
    {
        var reader = CreateReader();
        await reader.GetAssetAsync("AAPL");
        var asset = await reader.GetAssetAsync(" aapl ");
        Assert.Equal(1, _inner.TotalCalls);
        Assert.Equal(" aapl ", asset.Ticker);
    }

    [Fact]
    public async Task EntriesExpire_AfterTtl()
    {
        var reader = CreateReader();
        await reader.GetAssetAsync("AAPL");
        _time.Advance(Ttl);
        await reader.GetAssetAsync("AAPL");
        Assert.Equal(2, _inner.CallsFor("AAPL"));
    }

    [Fact]
    public async Task ConcurrentRequests_ForSameTicker_IssueSingleUpstreamCall()
    {
        var gate = new TaskCompletionSource<Asset>(TaskCreationOptions.RunContinuationsAsynchronously);
        _inner.Handler = _ => gate.Task;
        var reader = CreateReader();
        var tasks = Enumerable.Range(0, 20).Select(_ => reader.GetAssetAsync("MSFT")).ToList();
        Assert.Equal(1, _inner.CallsFor("MSFT"));
        gate.SetResult(new Asset("MSFT", 420m));
        var results = await Task.WhenAll(tasks);
        Assert.All(results, a => Assert.Equal(420m, a.CurrentPrice));
        Assert.Equal(1, _inner.CallsFor("MSFT"));
    }

    [Fact]
    public async Task ParallelRequests_FromManyThreads_IssueSingleUpstreamCall()
    {
        _inner.Handler = async ticker =>
        {
            await Task.Delay(50);
            return new Asset(ticker, 10m);
        };
        var reader = CreateReader();
        var tasks = Enumerable.Range(0, 50).Select(_ => Task.Run(() => reader.GetAssetAsync("GOOG"))).ToArray();
        await Task.WhenAll(tasks);
        Assert.Equal(1, _inner.CallsFor("GOOG"));
    }

    [Fact]
    public async Task GetAssetsAsync_DeduplicatesAndReusesCache()
    {
        var reader = CreateReader();
        await reader.GetAssetAsync("AAPL");
        var assets = (await reader.GetAssetsAsync(["AAPL", "MSFT", "msft"])).ToList();
        Assert.Equal(["AAPL", "MSFT", "msft"], assets.Select(a => a.Ticker));
        Assert.Equal(1, _inner.CallsFor("AAPL"));
        Assert.Equal(1, _inner.CallsFor("MSFT"));
    }

    [Fact]
    public async Task FailedCalls_AreNotCached()
    {
        var shouldFail = true;
        _inner.Handler = ticker => shouldFail
            ? Task.FromException<Asset>(new HttpRequestException("429"))
            : Task.FromResult(new Asset(ticker, 5m));
        var reader = CreateReader();
        await Assert.ThrowsAsync<HttpRequestException>(() => reader.GetAssetAsync("AAPL"));
        shouldFail = false;
        var asset = await reader.GetAssetAsync("AAPL");
        Assert.Equal(5m, asset.CurrentPrice);
        Assert.Equal(2, _inner.CallsFor("AAPL"));
        Assert.NotNull(reader.GetLastUpdated("AAPL"));
    }

    [Fact]
    public async Task ZeroPrices_AreNotCached()
    {
        _inner.Handler = ticker => Task.FromResult(new Asset(ticker, decimal.Zero));
        var reader = CreateReader();
        await reader.GetAssetAsync("AAPL");
        await reader.GetAssetAsync("AAPL");
        Assert.Equal(2, _inner.CallsFor("AAPL"));
        Assert.Null(reader.GetLastUpdated("AAPL"));
    }

    [Fact]
    public async Task Invalidate_RefetchesOnlyThatTicker()
    {
        var reader = CreateReader();
        await reader.GetAssetsAsync(["AAPL", "MSFT"]);
        reader.Invalidate("aapl");
        await reader.GetAssetsAsync(["AAPL", "MSFT"]);
        Assert.Equal(2, _inner.CallsFor("AAPL"));
        Assert.Equal(1, _inner.CallsFor("MSFT"));
    }

    [Fact]
    public async Task Clear_RefetchesAllTickers()
    {
        var reader = CreateReader();
        await reader.GetAssetsAsync(["AAPL", "MSFT"]);
        reader.Clear();
        await reader.GetAssetsAsync(["AAPL", "MSFT"]);
        Assert.Equal(2, _inner.CallsFor("AAPL"));
        Assert.Equal(2, _inner.CallsFor("MSFT"));
    }

    [Fact]
    public async Task Clear_WhileRequestInFlight_DoesNotCacheStaleResult()
    {
        var gate = new TaskCompletionSource<Asset>(TaskCreationOptions.RunContinuationsAsynchronously);
        _inner.Handler = _ => gate.Task;
        var reader = CreateReader();
        var pending = reader.GetAssetAsync("AAPL");
        reader.Clear();
        gate.SetResult(new Asset("AAPL", 1m));
        await pending;
        _inner.Handler = ticker => Task.FromResult(new Asset(ticker, 2m));
        var fresh = await reader.GetAssetAsync("AAPL");
        Assert.Equal(2m, fresh.CurrentPrice);
        Assert.Equal(2, _inner.CallsFor("AAPL"));
    }

    [Fact]
    public async Task ZeroTtl_DisablesCaching()
    {
        var reader = CreateReader(TimeSpan.Zero);
        await reader.GetAssetAsync("AAPL");
        await reader.GetAssetAsync("AAPL");
        Assert.Equal(2, _inner.CallsFor("AAPL"));
    }

    [Fact]
    public async Task GetLastUpdated_ReturnsFetchTime_UntilExpired()
    {
        var reader = CreateReader();
        var fetchedAt = _time.GetUtcNow();
        await reader.GetAssetAsync("AAPL");
        _time.Advance(TimeSpan.FromMinutes(1));
        Assert.Equal(fetchedAt, reader.GetLastUpdated("aapl"));
        _time.Advance(Ttl);
        Assert.Null(reader.GetLastUpdated("AAPL"));
    }

    [Fact]
    public async Task GetOldestUpdate_ReturnsOldestFreshEntry()
    {
        var reader = CreateReader();
        var oldest = _time.GetUtcNow();
        await reader.GetAssetAsync("AAPL");
        _time.Advance(TimeSpan.FromMinutes(1));
        await reader.GetAssetAsync("MSFT");
        Assert.Equal(oldest, reader.GetOldestUpdate(["AAPL", "MSFT", null, "UNKNOWN"]));
        Assert.Null(reader.GetOldestUpdate(["UNKNOWN"]));
    }

    [Fact]
    public void Constructor_RejectsNegativeTtl()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => CreateReader(TimeSpan.FromSeconds(-1)));
    }
}
