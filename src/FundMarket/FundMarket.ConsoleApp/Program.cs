using FundMarket.Core;
using FundMarket.Database;
using FundMarket.Reader.Logic;
using Microsoft.EntityFrameworkCore;

// setup for testing
string? apiKey = Environment.GetEnvironmentVariable(Constants.FinnhubApiKeyEnvVar);
DbContextOptionsBuilder optionsBuilder = new();
var dbPath = Path.Combine(AppContext.BaseDirectory, Constants.DatabaseFileName);
optionsBuilder.UseSqlite($"Data Source={dbPath}");
await using StockMarketContext context = new StockMarketContext(optionsBuilder.Options);
DatabaseInitializer.EnsureInitialized(context);
IUnitOfWork unitOfWork = new UnitOfWork(context);
// ReSharper disable once UnusedVariable
IAssetReader reader = new CachedAssetReader(new FinnhubStockReader(apiKey),
    PriceCacheSettings.ResolveTimeToLive(Environment.GetEnvironmentVariable(Constants.PriceCacheTtlSecondsEnvVar)));
// ReSharper disable once UnusedVariable
IStockService stockService = new StockDataService(unitOfWork, reader);

// do your tests...
