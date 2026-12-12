using FundMarket.Core.Models;
using FundMarket.Database.Models;
using FundMarket.Reader.Model;

namespace FundMarket.Core.Tests;

public class RecommendationOrderServiceTests
{
    [Fact]
    public async Task PrepareOrderDraftAsync_ResolvesExistingTickerPrice()
    {
        var stockService = new FakeStockService();
        stockService.Tickers.Add(new Ticker { Id = Guid.NewGuid(), Name = "AAPL" });
        stockService.Prices["AAPL"] = 215.50m;
        var service = new RecommendationOrderService(stockService);
        var draft = await service.PrepareOrderDraftAsync("aapl", "Buy", 3m, 100m);
        Assert.Equal("AAPL", draft.Ticker);
        Assert.Equal(Constants.BuyAction, draft.Action);
        Assert.Equal(3m, draft.Qty);
        Assert.Equal(215.50m, draft.Price);
        Assert.True(draft.TickerExists);
    }

    [Fact]
    public async Task PrepareOrderDraftAsync_ForMissingTickerUsesAssetReaderOrFallbackPrice()
    {
        var stockService = new FakeStockService();
        var reader = new FakeAssetReader
        {
            Handler = ticker => Task.FromResult(new Asset(ticker, 310m))
        };
        var service = new RecommendationOrderService(stockService, reader);
        var draft = await service.PrepareOrderDraftAsync("VOO", "Buy", 2m, 250m);
        Assert.False(draft.TickerExists);
        Assert.Equal(310m, draft.Price);
        var failingReader = new FakeAssetReader
        {
            Handler = _ => Task.FromException<Asset>(new InvalidOperationException("offline"))
        };
        var fallbackService = new RecommendationOrderService(stockService, failingReader);
        var fallbackDraft = await fallbackService.PrepareOrderDraftAsync("VOO", "Buy", 2m, 250m);
        Assert.False(fallbackDraft.TickerExists);
        Assert.Equal(250m, fallbackDraft.Price);
    }

    [Fact]
    public async Task ExecuteOrderAsync_RecordsBuyOrderForExistingTickerWithoutAddingTicker()
    {
        var stockService = new FakeStockService();
        stockService.Tickers.Add(new Ticker { Id = Guid.NewGuid(), Name = "AAPL" });
        var service = new RecommendationOrderService(stockService);
        var date = new DateTime(2026, 12, 12);
        var result = await service.ExecuteOrderAsync(new RecommendationOrderRequest("aapl", "Buy", 2m, 210m, date, true));
        Assert.False(result.TickerAdded);
        Assert.Empty(stockService.AddedTickers);
        var order = Assert.Single(stockService.BuyOrders);
        Assert.Equal("AAPL", order.Ticker);
        Assert.Equal(2m, order.Qty);
        Assert.Equal(210m, order.Price);
        Assert.Equal(date, order.Date);
    }

    [Fact]
    public async Task ExecuteOrderAsync_AddsMissingTickerBeforeBuyWhenAllowed()
    {
        var stockService = new FakeStockService();
        var service = new RecommendationOrderService(stockService);
        var date = new DateTime(2026, 12, 12);
        var result = await service.ExecuteOrderAsync(new RecommendationOrderRequest("VOO", "Buy", 1.5m, 500m, date, true));
        Assert.True(result.TickerAdded);
        Assert.Equal(["VOO"], stockService.AddedTickers);
        var order = Assert.Single(stockService.BuyOrders);
        Assert.Equal("VOO", order.Ticker);
        Assert.Equal(1.5m, order.Qty);
        Assert.Equal(500m, order.Price);
    }

    [Fact]
    public async Task ExecuteOrderAsync_ThrowsForMissingTickerWhenNotAddedOrWhenSelling()
    {
        var stockService = new FakeStockService();
        var service = new RecommendationOrderService(stockService);
        var buyEx = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.ExecuteOrderAsync(new RecommendationOrderRequest("VOO", "Buy", 1m, 500m, DateTime.Now, false)));
        Assert.Equal(Messages.TickerNotFound, buyEx.Message);
        var sellEx = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.ExecuteOrderAsync(new RecommendationOrderRequest("VOO", "Sell", 1m, 500m, DateTime.Now, true)));
        Assert.Equal(Messages.TickerNotFound, sellEx.Message);
        Assert.Empty(stockService.AddedTickers);
    }

    [Fact]
    public async Task ExecuteOrderAsync_RecordsSellOrderForExistingTicker()
    {
        var stockService = new FakeStockService();
        stockService.Tickers.Add(new Ticker { Id = Guid.NewGuid(), Name = "MSFT" });
        var service = new RecommendationOrderService(stockService);
        var date = new DateTime(2026, 12, 12);
        var result = await service.ExecuteOrderAsync(new RecommendationOrderRequest("msft", "Sell", 1m, 420m, date, false));
        Assert.False(result.TickerAdded);
        Assert.Equal(Constants.SellAction, result.Action);
        var sale = Assert.Single(stockService.SellOrders);
        Assert.Equal("MSFT", sale.Ticker);
        Assert.Equal(1m, sale.Qty);
        Assert.Equal(420m, sale.Price);
    }

    [Theory]
    [InlineData("", "Buy", 1, 100, Messages.TickerRequired)]
    [InlineData("AAPL", "Hold", 1, 100, Messages.UnsupportedRecommendationAction)]
    [InlineData("AAPL", "Buy", 0, 100, Messages.QuantityMustBePositive)]
    [InlineData("AAPL", "Buy", 1, -5, Messages.PriceCannotBeNegative)]
    public async Task ExecuteOrderAsync_ValidatesRequestFields(
        string ticker,
        string action,
        decimal qty,
        decimal price,
        string expectedMessage)
    {
        var stockService = new FakeStockService();
        stockService.Tickers.Add(new Ticker { Id = Guid.NewGuid(), Name = "AAPL" });
        var service = new RecommendationOrderService(stockService);
        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.ExecuteOrderAsync(new RecommendationOrderRequest(ticker, action, qty, price, DateTime.Now, false)));
        Assert.Equal(expectedMessage, ex.Message);
    }
}
