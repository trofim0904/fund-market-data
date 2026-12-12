using System.Linq.Expressions;
using FundMarket.Core.Models;
using FundMarket.Database;
using FundMarket.Database.Models;
using FundMarket.Database.Repository;
using FundMarket.Reader.Logic;
using FundMarket.Reader.Model;

namespace FundMarket.Core.Tests;

internal sealed class FakeStockService : IStockService
{
    public List<Ticker> Tickers { get; } = [];

    public List<AssetPurchase> BuyOrders { get; } = [];

    public List<AssetSale> SellOrders { get; } = [];

    public AssetsSummary Summary { get; set; } = new();

    public Dictionary<string, decimal> Prices { get; } = new(StringComparer.OrdinalIgnoreCase);

    public List<string> AddedTickers { get; } = [];

    public Func<string, Task<decimal>>? PriceHandler { get; set; }

    public Task AddTickerAsync(string name)
    {
        var normalized = name.Trim().ToUpperInvariant();
        AddedTickers.Add(normalized);
        if (!Tickers.Any(t => string.Equals(t.Name, normalized, StringComparison.OrdinalIgnoreCase)))
        {
            Tickers.Add(new Ticker { Id = Guid.NewGuid(), Name = normalized });
        }
        return Task.CompletedTask;
    }

    public Task DeleteTickerAsync(string name) => Task.CompletedTask;

    public Task UpdateTickerAsync(string name, decimal percent, bool isIgnored) => Task.CompletedTask;

    public Task<AssetsSummary> GetBoughtAssetsAsync() => Task.FromResult(Summary);

    public Task BuyAssetAsync(string name, decimal buyOrderQty, decimal buyOrderPrice, DateTime buyOrderDate)
    {
        var normalized = name.Trim().ToUpperInvariant();
        if (!Tickers.Any(t => string.Equals(t.Name, normalized, StringComparison.OrdinalIgnoreCase)))
        {
            throw new Exception(Messages.TickerNotFound);
        }
        BuyOrders.Add(new AssetPurchase
        {
            Id = Guid.NewGuid(),
            Ticker = normalized,
            Qty = buyOrderQty,
            Price = buyOrderPrice,
            Date = buyOrderDate
        });
        return Task.CompletedTask;
    }

    public Task DeleteBuyAssetOrder(Guid id) => Task.CompletedTask;

    public Task UpdateBuyAssetOrder(Guid id, string name, decimal qty, decimal price, DateTime date) => Task.CompletedTask;

    public Task<IEnumerable<AssetPurchase>> GetAllBuyOrders() => Task.FromResult<IEnumerable<AssetPurchase>>(BuyOrders);

    public Task SellAssetAsync(string name, decimal sellOrderQty, decimal sellOrderPrice, DateTime sellOrderDate)
    {
        var normalized = name.Trim().ToUpperInvariant();
        if (!Tickers.Any(t => string.Equals(t.Name, normalized, StringComparison.OrdinalIgnoreCase)))
        {
            throw new Exception(Messages.TickerNotFound);
        }
        SellOrders.Add(new AssetSale
        {
            Id = Guid.NewGuid(),
            Ticker = normalized,
            Qty = sellOrderQty,
            Price = sellOrderPrice,
            Date = sellOrderDate
        });
        return Task.CompletedTask;
    }

    public Task DeleteSellAssetOrder(Guid id) => Task.CompletedTask;

    public Task UpdateSellAssetOrder(Guid id, string name, decimal qty, decimal price, DateTime date) => Task.CompletedTask;

    public Task<IEnumerable<AssetSale>> GetAllSellOrders() => Task.FromResult<IEnumerable<AssetSale>>(SellOrders);

    public Task<IEnumerable<Ticker>> GetAllTickersAsync() => Task.FromResult<IEnumerable<Ticker>>(Tickers);

    public Task<decimal> GetCurrentPriceAsync(string name)
    {
        if (PriceHandler != null)
        {
            return PriceHandler(name);
        }
        return Task.FromResult(Prices.GetValueOrDefault(name.Trim().ToUpperInvariant(), decimal.Zero));
    }
}

internal sealed class FakeAISettingsService : IAISettingsService
{
    public AIRecommendationSettings Settings { get; } = new()
    {
        Provider = AIProviderNames.OpenAI,
        Model = "gpt-4o-mini",
        ApiKey = "test-key",
        RiskTolerancePercent = 25m
    };

    public Task LoadAsync() => Task.CompletedTask;

    public Task SaveAsync() => Task.CompletedTask;
}

internal sealed class FakeAIProviderClient(Func<string> responseFactory) : IAIProviderClient
{
    public string ProviderName => AIProviderNames.OpenAI;

    public IReadOnlyList<string> SupportedModels { get; } = ["gpt-4o-mini"];

    public Task<string> GetRecommendationsAsync(AIRecommendationSettings settings, string payloadJson)
    {
        return Task.FromResult(responseFactory());
    }

    public Task TestConnectionAsync(AIRecommendationSettings settings) => Task.CompletedTask;
}

internal sealed class FakeAIProviderFactory(IAIProviderClient client) : IAIProviderFactory
{
    public IAIProviderClient GetClient(string providerName) => client;

    public IReadOnlyList<AIProviderDefinition> GetProviders() => [];
}

internal sealed class FakeAssetReader : IAssetReader
{
    public Func<string, Task<Asset>> Handler { get; set; } = ticker => Task.FromResult(new Asset(ticker, 100m));

    public Task<Asset> GetAssetAsync(string ticker) => Handler(ticker);

    public async Task<IEnumerable<Asset>> GetAssetsAsync(IEnumerable<string> tickers)
    {
        var results = new List<Asset>();
        foreach (var ticker in tickers)
        {
            results.Add(await GetAssetAsync(ticker));
        }
        return results;
    }
}

internal sealed class InMemoryRepository<T>(List<T> items) : IRepository<T> where T : class
{
    public IEnumerable<T> Get() => items;

    public IEnumerable<T> Get(Expression<Func<T, bool>> predicate)
    {
        return items.Where(predicate.Compile());
    }

    public void Insert(T record) => items.Add(record);

    public void Delete(T record) => items.Remove(record);

    public void DeleteRange(IEnumerable<T> records)
    {
        foreach (var record in records.ToList())
        {
            items.Remove(record);
        }
    }

    public void Update(T record)
    {
    }

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;
}

internal sealed class FakeUnitOfWork : IUnitOfWork
{
    public List<Ticker> Tickers { get; } = [];

    public List<AssetPurchase> Purchases { get; } = [];

    public List<AssetSale> Sales { get; } = [];

    public List<AISettings> AISettingsList { get; } = [];

    public IRepository<Ticker> TickerRepository => new InMemoryRepository<Ticker>(Tickers);

    public IRepository<AssetPurchase> PurchaseRepository => new InMemoryRepository<AssetPurchase>(Purchases);

    public IRepository<AssetSale> SaleRepository => new InMemoryRepository<AssetSale>(Sales);

    public IRepository<AISettings> AISettingsRepository => new InMemoryRepository<AISettings>(AISettingsList);

    public Task<int> SaveChangesAsync() => Task.FromResult(0);

    public void Dispose()
    {
    }
}
