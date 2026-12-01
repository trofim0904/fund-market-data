using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Text;
using System.Windows.Data;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FundMarket.Core;
using FundMarket.Core.Models;
using FundMarket.Desktop.Models;
using FundMarket.Reader.Logic;
using Microsoft.Win32;
using Microsoft.Extensions.Logging;

namespace FundMarket.Desktop.ViewModels;

public partial class TickersViewModel(IStockService stockService, 
    TickerCsvExporter tickerCsvExporter, IAssetPriceCache priceCache, ILogger<TickersViewModel> logger) 
    : BaseViewModel(logger)
{
    private ICollectionView? _filteredTickers;

    [ObservableProperty] 
    private string _newTicker = string.Empty;

    [ObservableProperty]
    private string _searchText = string.Empty;

    [ObservableProperty]
    private DateTime? _pricesUpdatedAt;

    [ObservableProperty] 
    private ObservableCollection<Ticker> _tickers = [];
    
    [ObservableProperty] 
    private ObservableCollection<Ticker> _activeTickers = [];

    [ObservableProperty]
    private decimal _totalNotIgnoredPercent;

    [ObservableProperty]
    private int _totalNotIgnoredTickers;

    [ObservableProperty] 
    private Ticker? _selectedTicker;

    public ICollectionView FilteredTickers
    {
        get
        {
            _filteredTickers ??= CreateFilteredView(Tickers);
            return _filteredTickers;
        }
    }

    partial void OnTickersChanged(ObservableCollection<Ticker> value)
    {
        _filteredTickers = CreateFilteredView(value);
        OnPropertyChanged(nameof(FilteredTickers));
    }

    partial void OnSearchTextChanged(string value)
    {
        RefreshFilteredView();
    }

    [RelayCommand]
    private void ClearSearch()
    {
        SearchText = string.Empty;
    }

    [RelayCommand]
    public async Task ReloadTickersAsync()
    {
        try
        {
            await RefreshTickerDataAsync();
        }
        catch (Exception e)
        {
            HandleError(e);
        }
    }

    [RelayCommand]
    private async Task RefreshPricesAsync()
    {
        try
        {
            priceCache.Clear();
            await RefreshTickerDataAsync();
        }
        catch (Exception e)
        {
            HandleError(e);
        }
    }

    [RelayCommand]
    private async Task ExportTickersAsCsvAsync()
    {
        try
        {
            var dialog = new SaveFileDialog
            {
                Filter = Constants.CsvFileFilter,
                FileName = $"{Constants.TickersCsvFilePrefix}{DateTime.Now.ToString(Constants.TickersCsvDateFormat)}{Constants.CsvFileExtension}"
            };
            if (dialog.ShowDialog() != true)
            {
                return;
            }
            var csv = tickerCsvExporter.CreateCsv(Tickers.Select(ticker => new TickerExportItem
            {
                Name = ticker.Name,
                IsIgnored = ticker.IsIgnored,
                ExpectedPercent = ticker.ExpectedPercent,
                CurrentPrice = ticker.CurrentPrice
            }));
            await File.WriteAllTextAsync(dialog.FileName, csv, Encoding.UTF8);
        }
        catch (Exception e)
        {
            HandleError(e);
        }
    }

    [RelayCommand]
    private async Task AddTickerAsync()
    {
        try
        {
            if (string.IsNullOrWhiteSpace(NewTicker))
            {
                return;
            }
            await stockService.AddTickerAsync(NewTicker);
            await RefreshTickerDataAsync();
            NewTicker = string.Empty;
        }
        catch (Exception e)
        {
            HandleError(e);
        }
    }

    [RelayCommand]
    private async Task DeleteTickerAsync()
    {
        try
        {
            if (SelectedTicker == null)
            {
                return;
            }
            await stockService.DeleteTickerAsync(SelectedTicker.Name);
            await RefreshTickerDataAsync();
        }
        catch (Exception e)
        {
            HandleError(e);
        }
    }

    [RelayCommand]
    private async Task SaveTickerAsync()
    {
        try
        {
            if (SelectedTicker == null)
            {
                return;
            }
            await stockService.UpdateTickerAsync(SelectedTicker.Name,
                SelectedTicker.ExpectedPercent, SelectedTicker.IsIgnored);
            UpdateTickerSummaries();
        }
        catch (Exception e)
        {
            HandleError(e);
        }
    }

    [RelayCommand]
    private async Task SaveAllTickersAsync()
    {
        try
        {
            foreach (var ticker in Tickers)
            {
                await stockService.UpdateTickerAsync(ticker.Name, ticker.ExpectedPercent, ticker.IsIgnored);
            }
            await RefreshTickerDataAsync();
        }
        catch (Exception e)
        {
            HandleError(e);
        }
    }

    private void UpdateTickerSummaries()
    {
        ActiveTickers = new ObservableCollection<Ticker>(Tickers.Where(t => !t.IsIgnored));
        TotalNotIgnoredPercent = Math.Round(Tickers.Where(t => !t.IsIgnored).Sum(t => t.ExpectedPercent), 2, MidpointRounding.ToEven);
        TotalNotIgnoredTickers = Tickers.Count(t => !t.IsIgnored);
    }

    private async Task RefreshTickerDataAsync()
    {
        var tickers = (await stockService.GetAllTickersAsync()).ToList();
        var mappedTickers = new List<Ticker>();
        foreach (var ticker in tickers)
        {
            mappedTickers.Add(new Ticker
            {
                Name = ticker.Name,
                ExpectedPercent = ticker.ExpectedPercent ?? decimal.Zero,
                IsIgnored = ticker.IsIgnored == true,
                CurrentPrice = ticker.IsIgnored == true 
                    ? decimal.Zero 
                    : await stockService.GetCurrentPriceAsync(ticker.Name)
            });
        }
        Tickers = new ObservableCollection<Ticker>(mappedTickers);
        UpdateTickerSummaries();
        PricesUpdatedAt = priceCache.GetOldestUpdate(mappedTickers.Where(t => !t.IsIgnored).Select(t => t.Name))?.LocalDateTime;
    }

    private ICollectionView CreateFilteredView(ObservableCollection<Ticker> source)
    {
        var view = CollectionViewSource.GetDefaultView(source);
        view.Filter = FilterTicker;
        return view;
    }

    private bool FilterTicker(object item)
    {
        if (string.IsNullOrWhiteSpace(SearchText))
        {
            return true;
        }
        return item is Ticker ticker && ticker.Name.Contains(SearchText.Trim(), StringComparison.OrdinalIgnoreCase);
    }

    private void RefreshFilteredView()
    {
        var view = FilteredTickers;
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
}
