using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FundMarket.Core;
using FundMarket.Database.Models;
using FundMarket.Desktop.Models;
using Microsoft.Extensions.Logging;

namespace FundMarket.Desktop.ViewModels;

public partial class SellViewModel(IStockService stockService, ILogger<SellViewModel> logger) : BaseViewModel(logger)
{
    [ObservableProperty]
    private SellOrder _sellOrder = new();

    [ObservableProperty]
    private SellOrder? _selectedHistoricalSellOrder;

    [ObservableProperty]
    private ObservableCollection<SellOrder> _sellOrders = [];

    [RelayCommand]
    private async Task SellAssetAsync()
    {
        try
        {
            if (string.IsNullOrWhiteSpace(SellOrder.Asset))
            {
                throw new InvalidOperationException(Messages.SelectAssetRequired);
            }
            if (SellOrder.Qty <= decimal.Zero)
            {
                throw new InvalidOperationException(Messages.QuantityMustBePositive);
            }
            if (SellOrder.Price < decimal.Zero)
            {
                throw new InvalidOperationException(Messages.PriceCannotBeNegative);
            }
            await stockService.SellAssetAsync(SellOrder.Asset.Trim().ToUpperInvariant(), SellOrder.Qty, SellOrder.Price, SellOrder.Date);
            await InitializeAsync();
            SellOrder = new SellOrder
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
    private async Task SetSellOrderPriceAsCurrentAsync()
    {
        try
        {
            if (string.IsNullOrWhiteSpace(SellOrder.Asset))
            {
                return;
            }
            SellOrder.Price = await stockService.GetCurrentPriceAsync(SellOrder.Asset);
        }
        catch (Exception e)
        {
            HandleError(e);
        }
    }

    [RelayCommand]
    private async Task DeleteHistoricalSellOrderAsync(SellOrder? order)
    {
        try
        {
            var target = order ?? SelectedHistoricalSellOrder;
            if (target == null || target.Id == Guid.Empty)
            {
                return;
            }
            await stockService.DeleteSellAssetOrder(target.Id);
            SellOrders.Remove(target);
        }
        catch (Exception e)
        {
            HandleError(e);
        }
    }

    [RelayCommand]
    private async Task SaveHistoricalSellOrderAsync(SellOrder? order)
    {
        try
        {
            var target = order ?? SelectedHistoricalSellOrder;
            if (target == null || target.Id == Guid.Empty)
            {
                return;
            }
            await stockService.UpdateSellAssetOrder(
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
        var sellOrders = await stockService.GetAllSellOrders();
        SellOrders = new ObservableCollection<SellOrder>(Map(sellOrders.OrderByDescending(o => o.Date)));
    }

    private static IEnumerable<SellOrder> Map(IEnumerable<AssetSale> sellOrders)
    {
        return sellOrders.Select(b => new SellOrder
        {
            Id = b.Id, Asset = b.Ticker!, Date = b.Date, Qty = b.Qty, Price = b.Price
        });
    }
}
