using FundMarket.Database.Models;
using FundMarket.Reader.Model;

namespace FundMarket.Core.Tests;

public class StockDataRecommendationServiceTests
{
    [Fact]
    public async Task GetAssetRecommendationAsync_PopulatesCurrentPriceAndEstimatedTotal()
    {
        var unitOfWork = new FakeUnitOfWork();
        unitOfWork.Tickers.Add(new Ticker { Id = Guid.NewGuid(), Name = "AAPL", ExpectedPercent = 40m });
        unitOfWork.Tickers.Add(new Ticker { Id = Guid.NewGuid(), Name = "VOO", ExpectedPercent = 40m });
        unitOfWork.Tickers.Add(new Ticker { Id = Guid.NewGuid(), Name = "MSFT", ExpectedPercent = 20m });
        unitOfWork.Purchases.Add(new AssetPurchase
        {
            Id = Guid.NewGuid(),
            Ticker = "AAPL",
            Qty = 2m,
            Price = 150m,
            Date = DateTime.UtcNow.AddDays(-5)
        });
        unitOfWork.Purchases.Add(new AssetPurchase
        {
            Id = Guid.NewGuid(),
            Ticker = "VOO",
            Qty = 1m,
            Price = 50m,
            Date = DateTime.UtcNow.AddDays(-5)
        });
        var reader = new FakeAssetReader
        {
            Handler = ticker => Task.FromResult(new Asset(ticker, ticker switch
            {
                "AAPL" => 150m,
                "MSFT" => 100m,
                _ => 50m
            }))
        };
        var service = new StockDataRecommendationService(unitOfWork, reader);
        var results = (await service.GetAssetRecommendationAsync(200m)).ToList();
        var msft = Assert.Single(results, r => r.Ticker == "MSFT");
        Assert.True(msft.NewAsset);
        Assert.Equal(1m, msft.Qty);
        Assert.Equal(100m, msft.CurrentPrice);
        Assert.Equal(100m, msft.EstimatedTotal);
        var voo = Assert.Single(results, r => r.Ticker == "VOO");
        Assert.False(voo.NewAsset);
        Assert.Equal(2m, voo.Qty);
        Assert.Equal(50m, voo.CurrentPrice);
        Assert.Equal(100m, voo.EstimatedTotal);
    }
}
