using FundMarket.Core.Extension;
using FundMarket.Core.Models;
using FundMarket.Database;
using FundMarket.Database.Models;
using FundMarket.Mapper;
using FundMarket.Reader.Logic;

namespace FundMarket.Core;
 
public class StockDataService(IUnitOfWork unitOfWork, IAssetReader reader) : IStockService
{
    public async Task AddTickerAsync(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return;
        }
        var ticker = name.Trim().ToUpper();
        if (!unitOfWork.TickerRepository.Get(t => t.Name == ticker).Any())
        {
            var asset = await reader.GetAssetAsync(ticker);
            unitOfWork.TickerRepository.Insert(DBModelMapper.MapTickerRecord(asset));
            await unitOfWork.SaveChangesAsync();
        }
    }

    public async Task DeleteTickerAsync(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return;
        }
        var ticker = name.Trim().ToUpper();
        var tickerToDelete = unitOfWork.TickerRepository.Get(t => t.Name == ticker).FirstOrDefault();
        if (tickerToDelete != null)
        {
            var tickerPurchases = unitOfWork.PurchaseRepository.Get(p => p.Ticker == ticker);
            var tickerSales = unitOfWork.SaleRepository.Get(s => s.Ticker == ticker);
            unitOfWork.PurchaseRepository.DeleteRange(tickerPurchases);
            unitOfWork.SaleRepository.DeleteRange(tickerSales);
            unitOfWork.TickerRepository.Delete(tickerToDelete);
            await unitOfWork.SaveChangesAsync();
        }
        else
        {
            throw new Exception(Messages.TickerNotFound);
        }
    }

    public async Task UpdateTickerAsync(string name, decimal percent, bool isIgnored)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return;
        }
        var ticker = name.Trim().ToUpper();
        var tickerToUpdate = unitOfWork.TickerRepository.Get(t => t.Name == ticker).FirstOrDefault();
        if (tickerToUpdate != null)
        {
            tickerToUpdate.ExpectedPercent = percent;
            tickerToUpdate.IsIgnored = isIgnored;
            unitOfWork.TickerRepository.Update(tickerToUpdate);
            await unitOfWork.SaveChangesAsync();
        }
        else
        {
            throw new Exception(Messages.TickerNotFound);
        }
    }

    public async Task BuyAssetAsync(string name, decimal buyOrderQty, decimal buyOrderPrice, DateTime buyOrderDate)
    {
        if (unitOfWork.TickerRepository.Get(t => t.Name == name).Any())
        {
            unitOfWork.PurchaseRepository.Insert(DBModelMapper.MapPurchase(name, buyOrderQty, buyOrderPrice,
                buyOrderDate));
            await unitOfWork.SaveChangesAsync();
        }
        else
        {
            throw new Exception(Messages.TickerNotFound);
        }
    }

    public async Task DeleteBuyAssetOrder(Guid id)
    {
        var order = unitOfWork.PurchaseRepository.Get(p => p.Id == id).First();
        unitOfWork.PurchaseRepository.Delete(order);
        await unitOfWork.SaveChangesAsync();
    }

    public async Task UpdateBuyAssetOrder(Guid id, string name, decimal qty, decimal price, DateTime date)
    {
        var order = unitOfWork.PurchaseRepository.Get(p => p.Id == id).First();
        order.Ticker = name;
        order.Date = date;
        order.Price = price;
        order.Qty = qty;
        unitOfWork.PurchaseRepository.Update(order);
        await unitOfWork.SaveChangesAsync();
    }

    public Task<IEnumerable<AssetPurchase>> GetAllBuyOrders()
    {
        return Task.FromResult(unitOfWork.PurchaseRepository.Get());
    }

    public async Task SellAssetAsync(string name, decimal sellOrderQty, decimal sellOrderPrice, DateTime sellOrderDate)
    {
        if (unitOfWork.TickerRepository.Get(t => t.Name == name).Any())
        {
            unitOfWork.SaleRepository.Insert(DBModelMapper.MapSale(name, sellOrderQty, sellOrderPrice, sellOrderDate));
            await unitOfWork.SaveChangesAsync();
        }
        else
        {
            throw new Exception(Messages.TickerNotFound);
        }
    }

    public async Task DeleteSellAssetOrder(Guid id) 
    {
        var order = unitOfWork.SaleRepository.Get(p => p.Id == id).First();
        unitOfWork.SaleRepository.Delete(order);
        await unitOfWork.SaveChangesAsync();
    }

    public async Task UpdateSellAssetOrder(Guid id, string name, decimal qty, decimal price, DateTime date)
    {
        var order = unitOfWork.SaleRepository.Get(p => p.Id == id).First();
        order.Ticker = name;
        order.Date = date;
        order.Price = price;
        order.Qty = qty;
        unitOfWork.SaleRepository.Update(order);
        await unitOfWork.SaveChangesAsync();
    }

    public Task<IEnumerable<AssetSale>> GetAllSellOrders()
    {
        return Task.FromResult(unitOfWork.SaleRepository.Get());
    }

    public Task<IEnumerable<Ticker>> GetAllTickersAsync()
    {
        return Task.FromResult<IEnumerable<Ticker>>(unitOfWork.TickerRepository.Get()
            .OrderBy(t => t.IsIgnored)
            .ThenByDescending(t => t.ExpectedPercent)
            .ThenBy(t => t.Name));
    }

    public async Task<decimal> GetCurrentPriceAsync(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            throw new Exception(Messages.TickerNotFound);
        }
        var ticker = name.Trim().ToUpper();
        var tickerExists = unitOfWork.TickerRepository.Get(t => t.Name == ticker).Any();
        if (!tickerExists)
        {
            throw new Exception(Messages.TickerNotFound);
        }
        var asset = await reader.GetAssetAsync(ticker);
        return asset.CurrentPrice;
    }

    public Task<AssetsSummary> GetBoughtAssetsAsync()
    {
        var tickers = unitOfWork.TickerRepository.Get(t => t.IsIgnored != true).GetWithExpectedPercent();
        var tickerNames = tickers.Select(t => t.Name).ToHashSet();
        var allPurchases = unitOfWork.PurchaseRepository.Get().ToList();
        var allSales = unitOfWork.SaleRepository.Get().ToList();
        return GetBoughtAssetsAsync(tickers, tickerNames, allPurchases, allSales);
    }

    private async Task<AssetsSummary> GetBoughtAssetsAsync(List<Ticker> tickers, HashSet<string> tickerNames,
        List<AssetPurchase> allPurchases, List<AssetSale> allSales)
    {
        var totalPurchase = Math.Round(allPurchases.Sum(p => p.Qty * p.Price), 2, MidpointRounding.ToEven);
        var totalSell = Math.Round(allSales.Sum(s => s.Qty * s.Price), 2, MidpointRounding.ToEven);
        var activePurchases = allPurchases.Where(p => p.Ticker != null && tickerNames.Contains(p.Ticker)).ToList();
        if (activePurchases.Count == 0)
        {
            return new AssetsSummary
            {
                TotalPurchase = totalPurchase,
                TotalSell = totalSell
            };
        }
        var activeSales = allSales.Where(s => s.Ticker != null && tickerNames.Contains(s.Ticker)).ToList();
        var assets = await reader.GetAssetsAsync(tickers.Select(t => t.Name));
        var assetSummaries = Utilities.CreateAssetSummary(activePurchases, activeSales, tickers, assets.ToList());
        var result = GetBoughtAssetsAsync(assetSummaries);
        result.TotalPurchase = totalPurchase;
        result.TotalSell = totalSell;
        return result;
    }

    private AssetsSummary GetBoughtAssetsAsync(IEnumerable<AssetSummaryItem> assetSummaries)
    {
        var result = new AssetsSummary();
        var items = assetSummaries.ToList();
        var pnl = decimal.Zero;
        var total = decimal.Zero;
        AssetSummaryItem? best = null;
        AssetSummaryItem? worst = null;
        foreach (var summary in items.OrderByDescending(s => s.Difference))
        {
            pnl += summary.Difference ?? decimal.Zero;
            total += summary.CurrentValue ?? decimal.Zero;
            best ??= summary;
            worst ??= summary;
            if (summary.Difference > best.Difference)
            {
                best = summary;
            }
            if (summary.Difference < worst.Difference)
            {
                worst = summary;
            }
            result.Assets.Add(summary);
        }
        result.TotalValue = Math.Round(total, 2, MidpointRounding.ToEven);
        result.TotalPnL = Math.Round(pnl, 2, MidpointRounding.ToEven);
        result.BestAsset = best?.Ticker;
        result.WorstAsset = worst?.Ticker;
        return result;
    }
}
