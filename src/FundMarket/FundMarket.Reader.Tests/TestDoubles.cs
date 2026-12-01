using System.Collections.Concurrent;
using FundMarket.Reader.Logic;
using FundMarket.Reader.Model;

namespace FundMarket.Reader.Tests;

internal sealed class FakeAssetReader : IAssetReader
{
    private readonly ConcurrentDictionary<string, int> _calls = new(StringComparer.Ordinal);

    public Func<string, Task<Asset>> Handler { get; set; } = ticker => Task.FromResult(new Asset(ticker, 100m));

    public int TotalCalls => _calls.Values.Sum();

    public int CallsFor(string ticker)
    {
        return _calls.GetValueOrDefault(ticker);
    }

    public Task<Asset> GetAssetAsync(string ticker)
    {
        _calls.AddOrUpdate(ticker, 1, (_, count) => count + 1);
        return Handler(ticker);
    }

    public async Task<IEnumerable<Asset>> GetAssetsAsync(IEnumerable<string> tickers)
    {
        return await Task.WhenAll(tickers.Select(GetAssetAsync));
    }
}

internal sealed class ManualTimeProvider(DateTimeOffset start) : TimeProvider
{
    private DateTimeOffset _now = start;

    public override DateTimeOffset GetUtcNow()
    {
        return _now;
    }

    public void Advance(TimeSpan delta)
    {
        _now = _now.Add(delta);
    }
}
