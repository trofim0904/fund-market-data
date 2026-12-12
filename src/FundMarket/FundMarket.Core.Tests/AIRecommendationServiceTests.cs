using FundMarket.Core.Models;
using FundMarket.Database.Models;
using FundMarket.Reader.Model;

namespace FundMarket.Core.Tests;

public class AIRecommendationServiceTests
{
    [Fact]
    public async Task GetRecommendationPlanAsync_ParsesEnrichedPlanAndRecommendations()
    {
        var stockService = CreateDefaultStockService();
        const string responseJson = """
        {
          "plan": {
            "portfolioAssessment": "Portfolio is concentrated in AAPL with cash available for diversification.",
            "shortTermIdeas": ["Deploy cash into underweight MSFT", "Trim excess AAPL exposure"],
            "midTermIdeas": ["Build a core ETF anchor in VOO"],
            "longTermIdeas": ["Compound dividend growth positions"],
            "nextSteps": ["Execute limit buy on MSFT", "Review allocation after 30 days"],
            "keyRisks": ["Single-stock tech concentration"]
          },
          "recommendations": [
            {
              "ticker": "MSFT",
              "action": "Buy",
              "qty": 2,
              "horizon": "Short",
              "reason": "Underweight core technology holding.",
              "nextStep": "Place a limit order near 400.00.",
              "riskPercent": 18.5,
              "newAsset": false
            },
            {
              "ticker": "AAPL",
              "action": "Sell",
              "qty": 1,
              "horizon": "Mid",
              "reason": "Trim overweight concentration.",
              "nextStep": "Scale out 1 share on strength.",
              "riskPercent": 22.0,
              "newAsset": false
            },
            {
              "ticker": "VOO",
              "action": "Buy",
              "qty": 1.5,
              "horizon": "Long",
              "reason": "Broad market diversification.",
              "nextStep": "Accumulate monthly.",
              "riskPercent": 12.0,
              "newAsset": true
            }
          ]
        }
        """;
        var assetReader = new FakeAssetReader
        {
            Handler = ticker => Task.FromResult(new Asset(ticker, ticker == "VOO" ? 500m : 100m))
        };
        var service = CreateService(stockService, () => responseJson, assetReader);
        var result = await service.GetRecommendationPlanAsync(1000m);
        Assert.True(result.Plan.HasContent);
        Assert.Equal("Portfolio is concentrated in AAPL with cash available for diversification.", result.Plan.PortfolioAssessment);
        Assert.Equal(2, result.Plan.ShortTermIdeas.Count);
        Assert.Single(result.Plan.MidTermIdeas);
        Assert.Single(result.Plan.LongTermIdeas);
        Assert.Equal(2, result.Plan.NextSteps.Count);
        Assert.Single(result.Plan.KeyRisks);
        Assert.Equal(3, result.Recommendations.Count);
        var msft = result.Recommendations[0];
        Assert.Equal("MSFT", msft.Ticker);
        Assert.Equal(Constants.ShortTermHorizon, msft.Horizon);
        Assert.Equal("Place a limit order near 400.00.", msft.NextStep);
        Assert.Equal(400m, msft.CurrentPrice);
        Assert.Equal(800m, msft.EstimatedTotal);
        Assert.False(msft.NewAsset);
        var aapl = result.Recommendations[1];
        Assert.Equal(Constants.SellAction, aapl.Action);
        Assert.Equal(Constants.MidTermHorizon, aapl.Horizon);
        Assert.Equal(200m, aapl.CurrentPrice);
        Assert.Equal(200m, aapl.EstimatedTotal);
        var voo = result.Recommendations[2];
        Assert.Equal(Constants.LongTermHorizon, voo.Horizon);
        Assert.True(voo.NewAsset);
        Assert.Equal(500m, voo.CurrentPrice);
        Assert.Equal(750m, voo.EstimatedTotal);
    }

    [Fact]
    public async Task GetRecommendationPlanAsync_NormalizesHorizonVariantsAndFallbacks()
    {
        var stockService = CreateDefaultStockService();
        const string responseJson = """
        ```json
        {
          "recommendations": [
            { "ticker": "AAPL", "action": "Buy", "qty": 1, "horizon": "short-term", "thesis": "Thesis fallback", "riskPercent": 10 },
            { "ticker": "MSFT", "action": "Buy", "qty": 1, "horizon": "Medium", "reason": "Mid move", "riskPercent": 15 },
            { "ticker": "VOO", "action": "Buy", "qty": 1, "horizon": "long_term", "reason": "Long move", "riskPercent": 12 },
            { "ticker": "NVDA", "action": "Buy", "qty": 1, "horizon": "forever", "reason": "Unknown horizon", "riskPercent": 35 }
          ]
        }
        ```
        """;
        var service = CreateService(stockService, () => responseJson);
        var result = await service.GetRecommendationPlanAsync(500m);
        Assert.False(result.Plan.HasContent);
        Assert.Equal(4, result.Recommendations.Count);
        Assert.Equal(Constants.ShortTermHorizon, result.Recommendations[0].Horizon);
        Assert.Equal("Thesis fallback", result.Recommendations[0].Reason);
        Assert.Equal(Constants.MidTermHorizon, result.Recommendations[1].Horizon);
        Assert.Equal(Constants.LongTermHorizon, result.Recommendations[2].Horizon);
        Assert.Null(result.Recommendations[3].Horizon);
        Assert.Null(result.Recommendations[3].NextStep);
    }

    [Fact]
    public async Task GetRecommendationPlanAsync_ParsesResilientPlanFormatsAndRootFallback()
    {
        var stockService = CreateDefaultStockService();
        const string responseJson = """
        {
          "summary": "Root level overview.",
          "shortTermIdeas": "Single string idea",
          "midTermIdeas": [
            { "title": "Core ETF", "detail": "Add gradually" },
            { "idea": "Trim overweight winners" }
          ],
          "keyRisks": ["", "   ", "Valuation risk"],
          "recommendations": [
            { "ticker": "AAPL", "action": "Buy", "qty": 1, "reason": "Add share", "riskPercent": 10 }
          ]
        }
        """;
        var service = CreateService(stockService, () => responseJson);
        var result = await service.GetRecommendationPlanAsync(300m);
        Assert.Equal("Root level overview.", result.Plan.PortfolioAssessment);
        Assert.Equal(["Single string idea"], result.Plan.ShortTermIdeas);
        Assert.Equal(["Core ETF: Add gradually", "Trim overweight winners"], result.Plan.MidTermIdeas);
        Assert.Empty(result.Plan.LongTermIdeas);
        Assert.Equal(["Valuation risk"], result.Plan.KeyRisks);
    }

    [Fact]
    public async Task GetRecommendationPlanAsync_CapsSellQtyToOwnedAndDropsUnownedSells()
    {
        var stockService = CreateDefaultStockService();
        const string responseJson = """
        {
          "recommendations": [
            { "ticker": "AAPL", "action": "Sell", "qty": 20, "reason": "Sell all", "riskPercent": 10 },
            { "ticker": "UNOWNED", "action": "Sell", "qty": 5, "reason": "Invalid sell", "riskPercent": 10 }
          ]
        }
        """;
        var service = CreateService(stockService, () => responseJson);
        var result = await service.GetRecommendationPlanAsync(0m);
        var single = Assert.Single(result.Recommendations);
        Assert.Equal("AAPL", single.Ticker);
        Assert.Equal(Constants.SellAction, single.Action);
        Assert.Equal(5m, single.Qty);
    }

    [Fact]
    public async Task GetRecommendationPlanAsync_HandlesPriceLookupFailureForNewTickerGracefully()
    {
        var stockService = CreateDefaultStockService();
        const string responseJson = """
        {
          "recommendations": [
            { "ticker": "NEWX", "action": "Buy", "qty": 2, "horizon": "Long", "reason": "New idea", "riskPercent": 20 }
          ]
        }
        """;
        var failingReader = new FakeAssetReader
        {
            Handler = _ => Task.FromException<Asset>(new HttpRequestException("429"))
        };
        var service = CreateService(stockService, () => responseJson, failingReader);
        var result = await service.GetRecommendationPlanAsync(500m);
        var rec = Assert.Single(result.Recommendations);
        Assert.Null(rec.CurrentPrice);
        Assert.Null(rec.EstimatedTotal);
    }

    [Fact]
    public async Task GetAssetRecommendationAsync_ReturnsRecommendationsFromPlan()
    {
        var stockService = CreateDefaultStockService();
        const string responseJson = """
        {
          "plan": { "portfolioAssessment": "Healthy" },
          "recommendations": [
            { "ticker": "AAPL", "action": "Buy", "qty": 1, "horizon": "Short", "reason": "Core", "riskPercent": 15 }
          ]
        }
        """;
        var service = CreateService(stockService, () => responseJson);
        var items = (await service.GetAssetRecommendationAsync(250m)).ToList();
        var rec = Assert.Single(items);
        Assert.Equal("AAPL", rec.Ticker);
        Assert.Equal(200m, rec.CurrentPrice);
    }

    private static FakeStockService CreateDefaultStockService()
    {
        var service = new FakeStockService();
        service.Tickers.Add(new Ticker { Id = Guid.NewGuid(), Name = "AAPL", ExpectedPercent = 50m });
        service.Tickers.Add(new Ticker { Id = Guid.NewGuid(), Name = "MSFT", ExpectedPercent = 50m });
        service.Prices["AAPL"] = 200m;
        service.Prices["MSFT"] = 400m;
        service.Summary = new AssetsSummary
        {
            TotalValue = 1400m
        };
        service.Summary.Assets.Add(new AssetSummaryItem { Ticker = "AAPL", Qty = 5m, CurrentPrice = 200m, ExpectedPercent = 50m, Percent = 71.4m });
        service.Summary.Assets.Add(new AssetSummaryItem { Ticker = "MSFT", Qty = 1m, CurrentPrice = 400m, ExpectedPercent = 50m, Percent = 28.6m });
        return service;
    }

    private static AIRecommendationService CreateService(
        FakeStockService stockService,
        Func<string> responseFactory,
        FakeAssetReader? assetReader = null)
    {
        var settingsService = new FakeAISettingsService();
        var client = new FakeAIProviderClient(responseFactory);
        var factory = new FakeAIProviderFactory(client);
        return new AIRecommendationService(stockService, settingsService, factory, assetReader);
    }
}
