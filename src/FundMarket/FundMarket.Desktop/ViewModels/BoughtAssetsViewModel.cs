using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Windows.Data;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FundMarket.Core;
using FundMarket.Core.Models;
using Microsoft.Extensions.Logging;

namespace FundMarket.Desktop.ViewModels;

public partial class BoughtAssetsViewModel(IStockService stockService, ILogger<BoughtAssetsViewModel> logger)
    : BaseViewModel(logger)
{
    private ICollectionView? _filteredAssets;

    [ObservableProperty] 
    private ObservableCollection<AssetSummaryItem> _boughtAssets = [];

    [ObservableProperty]
    private AssetsSummary _assetSummary = new();

    [ObservableProperty]
    private string _searchText = string.Empty;

    public ICollectionView FilteredAssets
    {
        get
        {
            _filteredAssets ??= CreateFilteredView(AssetSummary.Assets);
            return _filteredAssets;
        }
    }

    partial void OnAssetSummaryChanged(AssetsSummary value)
    {
        _filteredAssets = CreateFilteredView(value.Assets);
        OnPropertyChanged(nameof(FilteredAssets));
    }

    partial void OnSearchTextChanged(string value)
    {
        FilteredAssets.Refresh();
    }

    [RelayCommand]
    private void ClearSearch()
    {
        SearchText = string.Empty;
    }

    [RelayCommand]
    private async Task SeeBoughtAssetsAsync()
    {
        try
        {
            AssetSummary = await stockService.GetBoughtAssetsAsync();
        }
        catch (Exception e)
        {
            HandleError(e);
        }
    }

    private ICollectionView CreateFilteredView(List<AssetSummaryItem> source)
    {
        var view = CollectionViewSource.GetDefaultView(source);
        view.Filter = FilterAsset;
        return view;
    }

    private bool FilterAsset(object item)
    {
        if (string.IsNullOrWhiteSpace(SearchText))
        {
            return true;
        }
        return item is AssetSummaryItem asset &&
               !string.IsNullOrWhiteSpace(asset.Ticker) &&
               asset.Ticker.Contains(SearchText.Trim(), StringComparison.OrdinalIgnoreCase);
    }
}
