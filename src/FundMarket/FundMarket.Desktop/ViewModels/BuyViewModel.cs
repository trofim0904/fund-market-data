using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FundMarket.Core;
using FundMarket.Database.Models;
using FundMarket.Desktop.Models;
using Microsoft.Extensions.Logging;

namespace FundMarket.Desktop.ViewModels;

public partial class BuyViewModel(IStockService stockService, ILogger<BuyViewModel> logger) : BaseViewModel(logger)
{
    [ObservableProperty]
    private BuyOrder _buyOrder = new();

    [ObservableProperty]
    private BuyOrder? _selectedHistoricalBuyOrder;

    [ObservableProperty]
    private ObservableCollection<BuyOrder> _buyOrders = [];

    [RelayCommand]
    private async Task BuyAssetAsync()
    {
        try
        {
            if (string.IsNullOrWhiteSpace(BuyOrder.Asset))
            {
                throw new InvalidOperationException(Messages.SelectAssetRequired);
            }
            if (BuyOrder.Qty <= decimal.Zero)
            {
                throw new InvalidOperationException(Messages.QuantityMustBePositive);
            }
            if (BuyOrder.Price < decimal.Zero)
            {
                throw new InvalidOperationException(Messages.PriceCannotBeNegative);
            }
            await stockService.BuyAssetAsync(BuyOrder.Asset.Trim().ToUpperInvariant(), BuyOrder.Qty, BuyOrder.Price, BuyOrder.Date);
            await InitializeAsync();
            BuyOrder = new BuyOrder
            {
                Status = Messages.OrderCompletedStatus,
                Date = DateTime.Now
            };
        }
        catch (Exception e)
        {
            HandleError(e);
        }
    }

    [RelayCommand]
    private async Task SetBuyOrderPriceAsCurrentAsync()
    {
        try
        {
            if (string.IsNullOrWhiteSpace(BuyOrder.Asset))
            {
                return;
            }
            BuyOrder.Price = await stockService.GetCurrentPriceAsync(BuyOrder.Asset);
        }
        catch (Exception e)
        {
            HandleError(e);
        }
    }

    [RelayCommand]
    private async Task DeleteHistoricalBuyOrderAsync(BuyOrder? order)
    {
        try
        {
            var target = order ?? SelectedHistoricalBuyOrder;
            if (target == null || target.Id == Guid.Empty)
            {
                return;
            }
            await stockService.DeleteBuyAssetOrder(target.Id);
            BuyOrders.Remove(target);
        }
        catch (Exception e)
        {
            HandleError(e);
        }
    }

    [RelayCommand]
    private async Task SaveHistoricalBuyOrderAsync(BuyOrder? order)
    {
        try
        {
            var target = order ?? SelectedHistoricalBuyOrder;
            if (target == null || target.Id == Guid.Empty)
            {
                return;
            }
            await stockService.UpdateBuyAssetOrder(
                target.Id,
                target.Asset.Trim().ToUpperInvariant(),
                target.Qty,
                target.Price,
                target.Date);
        }
        catch (Exception e)
        {
            HandleError(e);
        }
    }

    public virtual async Task InitializeAsync()
    {
        var buyOrders = await stockService.GetAllBuyOrders();
        BuyOrders = new ObservableCollection<BuyOrder>(Map(buyOrders.OrderByDescending(o => o.Date)));
    }

    private static IEnumerable<BuyOrder> Map(IEnumerable<AssetPurchase> buyOrders)
    {
        return buyOrders.Select(b => new BuyOrder
        {
            Id = b.Id, Asset = b.Ticker!, Date = b.Date, Qty = b.Qty, Price = b.Price
        });
    }
}
