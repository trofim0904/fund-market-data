using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Windows.Data;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FundMarket.Core;
using FundMarket.Core.Models;
using FundMarket.Reader.Logic;
using Microsoft.Extensions.Logging;

namespace FundMarket.Desktop.ViewModels;

public partial class BoughtAssetsViewModel(IStockService stockService, IAssetPriceCache priceCache,
    ILogger<BoughtAssetsViewModel> logger)
    : BaseViewModel(logger)
{
    public const string OpenHoldingsTab = "OpenHoldings";
    public const string RealizedTradesTab = "RealizedTrades";
    public const string RealizedByTickerTab = "RealizedByTicker";
    public const string TimelineModeAll = "All";
    public const string TimelineModeCashFlow = "CashFlow";
    public const string TimelineModeRealized = "Realized";
    private ICollectionView? _filteredAssets;
    private ICollectionView? _filteredRealizedTrades;
    private ICollectionView? _filteredRealizedTickerSummaries;

    [ObservableProperty]
    private ObservableCollection<AssetSummaryItem> _boughtAssets = [];

    [ObservableProperty]
    private AssetsSummary _assetSummary = new();

    [ObservableProperty]
    private string _searchText = string.Empty;

    [ObservableProperty]
    private bool _isLoading;

    [ObservableProperty]
    private string _selectedBreakdownTab = OpenHoldingsTab;

    [ObservableProperty]
    private string _selectedTimelineMode = TimelineModeAll;

    [ObservableProperty]
    private DateTime? _pricesUpdatedAt;

    public bool IsNotLoading => !IsLoading;

    public bool IsOpenHoldingsSelected => string.Equals(SelectedBreakdownTab, OpenHoldingsTab, StringComparison.Ordinal);

    public bool IsRealizedTradesSelected => string.Equals(SelectedBreakdownTab, RealizedTradesTab, StringComparison.Ordinal);

    public bool IsRealizedByTickerSelected => string.Equals(SelectedBreakdownTab, RealizedByTickerTab, StringComparison.Ordinal);

    public bool IsTimelineAllSelected => string.Equals(SelectedTimelineMode, TimelineModeAll, StringComparison.Ordinal);

    public bool IsTimelineCashFlowSelected => string.Equals(SelectedTimelineMode, TimelineModeCashFlow, StringComparison.Ordinal);

    public bool IsTimelineRealizedSelected => string.Equals(SelectedTimelineMode, TimelineModeRealized, StringComparison.Ordinal);

    public ICollectionView FilteredAssets
    {
        get
        {
            _filteredAssets ??= CreateFilteredView(AssetSummary.Assets, FilterAsset);
            return _filteredAssets;
        }
    }

    public ICollectionView FilteredRealizedTrades
    {
        get
        {
            _filteredRealizedTrades ??= CreateFilteredView(AssetSummary.RealizedTrades, FilterRealizedTrade);
            return _filteredRealizedTrades;
        }
    }

    public ICollectionView FilteredRealizedTickerSummaries
    {
        get
        {
            _filteredRealizedTickerSummaries ??= CreateFilteredView(AssetSummary.RealizedTickerSummaries, FilterRealizedTickerSummary);
            return _filteredRealizedTickerSummaries;
        }
    }

    partial void OnAssetSummaryChanged(AssetsSummary value)
    {
        _filteredAssets = CreateFilteredView(value.Assets, FilterAsset);
        _filteredRealizedTrades = CreateFilteredView(value.RealizedTrades, FilterRealizedTrade);
        _filteredRealizedTickerSummaries = CreateFilteredView(value.RealizedTickerSummaries, FilterRealizedTickerSummary);
        OnPropertyChanged(nameof(FilteredAssets));
        OnPropertyChanged(nameof(FilteredRealizedTrades));
        OnPropertyChanged(nameof(FilteredRealizedTickerSummaries));
    }

    partial void OnSearchTextChanged(string value)
    {
        FilteredAssets.Refresh();
        FilteredRealizedTrades.Refresh();
        FilteredRealizedTickerSummaries.Refresh();
    }

    partial void OnIsLoadingChanged(bool value)
    {
        OnPropertyChanged(nameof(IsNotLoading));
    }

    partial void OnSelectedBreakdownTabChanged(string value)
    {
        OnPropertyChanged(nameof(IsOpenHoldingsSelected));
        OnPropertyChanged(nameof(IsRealizedTradesSelected));
        OnPropertyChanged(nameof(IsRealizedByTickerSelected));
    }

    partial void OnSelectedTimelineModeChanged(string value)
    {
        OnPropertyChanged(nameof(IsTimelineAllSelected));
        OnPropertyChanged(nameof(IsTimelineCashFlowSelected));
        OnPropertyChanged(nameof(IsTimelineRealizedSelected));
    }

    [RelayCommand]
    private void ClearSearch()
    {
        SearchText = string.Empty;
    }

    [RelayCommand]
    private void SelectBreakdownTab(string? tabKey)
    {
        if (!string.IsNullOrWhiteSpace(tabKey))
        {
            SelectedBreakdownTab = tabKey;
        }
    }

    [RelayCommand]
    private void SelectTimelineMode(string? mode)
    {
        if (!string.IsNullOrWhiteSpace(mode))
        {
            SelectedTimelineMode = mode;
        }
    }

    [RelayCommand]
    private Task SeeBoughtAssetsAsync()
    {
        return LoadBoughtAssetsAsync(forceRefresh: false);
    }

    [RelayCommand]
    private Task RefreshBoughtAssetsPricesAsync()
    {
        return LoadBoughtAssetsAsync(forceRefresh: true);
    }

    private async Task LoadBoughtAssetsAsync(bool forceRefresh)
    {
        if (IsLoading)
        {
            return;
        }
        IsLoading = true;
        try
        {
            if (forceRefresh)
            {
                priceCache.Clear();
            }
            AssetSummary = await stockService.GetBoughtAssetsAsync();
            PricesUpdatedAt = priceCache.GetOldestUpdate(AssetSummary.Assets.Select(a => a.Ticker))?.LocalDateTime;
        }
        catch (Exception e)
        {
            HandleError(e);
        }
        finally
        {
            IsLoading = false;
        }
    }

    private static ICollectionView CreateFilteredView<T>(List<T> source, Predicate<object> filter)
    {
        var view = CollectionViewSource.GetDefaultView(source);
        view.Filter = filter;
        return view;
    }

    private bool FilterAsset(object item)
    {
        return MatchesSearch(item is AssetSummaryItem asset ? asset.Ticker : null);
    }

    private bool FilterRealizedTrade(object item)
    {
        return MatchesSearch(item is RealizedTradeItem trade ? trade.Ticker : null);
    }

    private bool FilterRealizedTickerSummary(object item)
    {
        return MatchesSearch(item is RealizedTickerSummary summary ? summary.Ticker : null);
    }

    private bool MatchesSearch(string? ticker)
    {
        if (string.IsNullOrWhiteSpace(SearchText))
        {
            return true;
        }
        return !string.IsNullOrWhiteSpace(ticker) &&
               ticker.Contains(SearchText.Trim(), StringComparison.OrdinalIgnoreCase);
    }
}
