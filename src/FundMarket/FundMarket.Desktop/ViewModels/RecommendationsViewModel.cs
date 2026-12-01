using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Net;
using System.Net.Http;
using System.Windows;
using System.Windows.Data;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FundMarket.Core;
using FundMarket.Core.Models;
using FundMarket.Desktop.Models;
using Microsoft.Extensions.Logging;

namespace FundMarket.Desktop.ViewModels;

public partial class RecommendationsViewModel(
    IStockDataRecommendationService recommendationService,
    IAIRecommendationService aiRecommendationService,
    IAISettingsService aiSettingsService,
    ILogger<RecommendationsViewModel> logger)
    : BaseViewModel(logger)
{
    private bool _aiSettingsLoaded;
    private ICollectionView? _filteredRecommendations;

    [ObservableProperty]
    private decimal _amountToInvest = decimal.Zero;

    [ObservableProperty]
    private ObservableCollection<Recommendation> _recommendations = [];

    [ObservableProperty]
    private string _searchText = string.Empty;

    [ObservableProperty]
    private ObservableCollection<RecommendationType> _recommendationTypes = new(Enum.GetValues<RecommendationType>());

    [ObservableProperty]
    private RecommendationType _selectedRecommendationType = RecommendationType.Default;

    [ObservableProperty]
    private string _status = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsNotBusy))]
    [NotifyCanExecuteChangedFor(nameof(RecommendAssetsCommand))]
    private bool _isBusy;

    public bool IsNotBusy => !IsBusy;

    public ICollectionView FilteredRecommendations
    {
        get
        {
            _filteredRecommendations ??= CreateFilteredView(Recommendations);
            return _filteredRecommendations;
        }
    }

    partial void OnRecommendationsChanged(ObservableCollection<Recommendation> value)
    {
        _filteredRecommendations = CreateFilteredView(value);
        OnPropertyChanged(nameof(FilteredRecommendations));
    }

    partial void OnSearchTextChanged(string value)
    {
        FilteredRecommendations.Refresh();
    }

    [RelayCommand]
    private void ClearSearch()
    {
        SearchText = string.Empty;
    }

    [RelayCommand(CanExecute = nameof(IsNotBusy))]
    private async Task RecommendAssetsAsync()
    {
        try
        {
            if (AmountToInvest < decimal.Zero)
            {
                throw new InvalidOperationException(Messages.AmountToInvestNegative);
            }
            IsBusy = true;
            var useAI = SelectedRecommendationType == RecommendationType.AI;
            Status = useAI
                ? Messages.GeneratingAIRecommendations
                : Messages.GeneratingPortfolioRecommendations;
            if (useAI && !_aiSettingsLoaded)
            {
                await aiSettingsService.LoadAsync();
                _aiSettingsLoaded = true;
            }
            var recommendation = (useAI
                ? await aiRecommendationService.GetAssetRecommendationAsync(AmountToInvest)
                : await recommendationService.GetAssetRecommendationAsync(AmountToInvest)).ToList();
            Recommendations = new ObservableCollection<Recommendation>(Map(recommendation));
            Status = recommendation.Count == 0
                ? Messages.NoRecommendationsGenerated
                : Messages.GeneratedRecommendations(recommendation.Count);
        }
        catch (HttpRequestException e) when (
            SelectedRecommendationType == RecommendationType.AI &&
            e.StatusCode == HttpStatusCode.TooManyRequests)
        {
            logger.LogWarning(e, Messages.AIRateLimitFallbackLog);
            Status = Messages.AIRateLimitFallingBack;
            var fallbackRecommendation = (await recommendationService.GetAssetRecommendationAsync(AmountToInvest)).ToList();
            Recommendations = new ObservableCollection<Recommendation>(Map(fallbackRecommendation));
            Status = Messages.AIRateLimitFallbackGenerated(fallbackRecommendation.Count);
            MessageBox.Show(
                Messages.AIRateLimitFallbackDialogMessage,
                Messages.RateLimitReachedTitle, MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception e)
        {
            Status = Messages.RecommendationsFailed;
            HandleError(e);
        }
        finally
        {
            IsBusy = false;
        }
    }

    private static IEnumerable<Recommendation> Map(IEnumerable<AssetRecommendation> recommendation)
    {
        return recommendation.Select(assetRecommendation => new Recommendation
        {
            NewAsset = assetRecommendation.NewAsset,
            Ticker = assetRecommendation.Ticker,
            Qty = assetRecommendation.Qty,
            Reason = assetRecommendation.Reason,
            Action = assetRecommendation.Action,
            RiskPercent = assetRecommendation.RiskPercent
        });
    }

    private ICollectionView CreateFilteredView(ObservableCollection<Recommendation> source)
    {
        var view = CollectionViewSource.GetDefaultView(source);
        view.Filter = FilterRecommendation;
        return view;
    }

    private bool FilterRecommendation(object item)
    {
        if (string.IsNullOrWhiteSpace(SearchText))
        {
            return true;
        }
        var query = SearchText.Trim();
        return item is Recommendation rec &&
               (rec.Ticker.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                rec.Action.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                rec.Reason.Contains(query, StringComparison.OrdinalIgnoreCase));
    }
}
