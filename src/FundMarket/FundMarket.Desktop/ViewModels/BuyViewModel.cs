using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Windows.Data;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FundMarket.Core;
using FundMarket.Database.Models;
using FundMarket.Desktop.Models;
using Microsoft.Extensions.Logging;

namespace FundMarket.Desktop.ViewModels;

public partial class BuyViewModel(IStockService stockService, ILogger<BuyViewModel> logger) : BaseViewModel(logger)
{
    private ICollectionView? _filteredBuyOrders;

    [ObservableProperty]
    private BuyOrder _buyOrder = new();

    [ObservableProperty]
    private BuyOrder? _selectedHistoricalBuyOrder;

    [ObservableProperty]
    private ObservableCollection<BuyOrder> _buyOrders = [];

    [ObservableProperty]
    private string _searchText = string.Empty;

    [ObservableProperty]
    private decimal _totalPurchased;

    public ICollectionView FilteredBuyOrders
    {
        get
        {
            _filteredBuyOrders ??= CreateFilteredView(BuyOrders);
            return _filteredBuyOrders;
        }
    }

    partial void OnBuyOrdersChanged(ObservableCollection<BuyOrder> value)
    {
        _filteredBuyOrders = CreateFilteredView(value);
        OnPropertyChanged(nameof(FilteredBuyOrders));
        RecalculateTotalPurchased();
    }

    partial void OnSearchTextChanged(string value)
    {
        RefreshFilteredView();
        RecalculateTotalPurchased();
    }

    [RelayCommand]
    private void ClearSearch()
    {
        SearchText = string.Empty;
    }

    [RelayCommand]
    private async Task ReloadBuyOrdersAsync()
    {
        try
        {
            await InitializeAsync();
        }
        catch (Exception e)
        {
            HandleError(e);
        }
    }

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
            RecalculateTotalPurchased();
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
            RecalculateTotalPurchased();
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

    private ICollectionView CreateFilteredView(ObservableCollection<BuyOrder> source)
    {
        var view = CollectionViewSource.GetDefaultView(source);
        view.Filter = FilterBuyOrder;
        return view;
    }

    private bool FilterBuyOrder(object item)
    {
        if (string.IsNullOrWhiteSpace(SearchText))
        {
            return true;
        }
        return item is BuyOrder order && order.Asset.Contains(SearchText.Trim(), StringComparison.OrdinalIgnoreCase);
    }

    private void RefreshFilteredView()
    {
        var view = FilteredBuyOrders;
        if (view is IEditableCollectionView editableView)
        {
            if (editableView.IsEditingItem)
            {
                editableView.CommitEdit();
            }
            if (editableView.IsAddingNew)
            {
                editableView.CommitNew();
            }
        }
        view.Refresh();
    }

    private void RecalculateTotalPurchased()
    {
        TotalPurchased = Math.Round(
            FilteredBuyOrders.Cast<BuyOrder>().Sum(order => order.Qty * order.Price),
            2,
            MidpointRounding.ToEven);
    }
}
