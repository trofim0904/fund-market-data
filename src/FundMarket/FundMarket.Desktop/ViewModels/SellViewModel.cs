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

public partial class SellViewModel(IStockService stockService, ILogger<SellViewModel> logger) : BaseViewModel(logger)
{
    private ICollectionView? _filteredSellOrders;

    [ObservableProperty]
    private SellOrder _sellOrder = new();

    [ObservableProperty]
    private SellOrder? _selectedHistoricalSellOrder;

    [ObservableProperty]
    private ObservableCollection<SellOrder> _sellOrders = [];

    [ObservableProperty]
    private string _searchText = string.Empty;

    [ObservableProperty]
    private decimal _totalSold;

    public ICollectionView FilteredSellOrders
    {
        get
        {
            _filteredSellOrders ??= CreateFilteredView(SellOrders);
            return _filteredSellOrders;
        }
    }

    partial void OnSellOrdersChanged(ObservableCollection<SellOrder> value)
    {
        _filteredSellOrders = CreateFilteredView(value);
        OnPropertyChanged(nameof(FilteredSellOrders));
        RecalculateTotalSold();
    }

    partial void OnSearchTextChanged(string value)
    {
        RefreshFilteredView();
        RecalculateTotalSold();
    }

    [RelayCommand]
    private void ClearSearch()
    {
        SearchText = string.Empty;
    }

    [RelayCommand]
    private async Task ReloadSellOrdersAsync()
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
            RecalculateTotalSold();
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
            RecalculateTotalSold();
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

    private ICollectionView CreateFilteredView(ObservableCollection<SellOrder> source)
    {
        var view = CollectionViewSource.GetDefaultView(source);
        view.Filter = FilterSellOrder;
        return view;
    }

    private bool FilterSellOrder(object item)
    {
        if (string.IsNullOrWhiteSpace(SearchText))
        {
            return true;
        }
        return item is SellOrder order && order.Asset.Contains(SearchText.Trim(), StringComparison.OrdinalIgnoreCase);
    }

    private void RefreshFilteredView()
    {
        var view = FilteredSellOrders;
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

    private void RecalculateTotalSold()
    {
        TotalSold = Math.Round(
            FilteredSellOrders.Cast<SellOrder>().Sum(order => order.Qty * order.Price),
            2,
            MidpointRounding.ToEven);
    }
}
