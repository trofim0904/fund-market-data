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
using FundMarket.Desktop.Services;
using Microsoft.Extensions.Logging;

namespace FundMarket.Desktop.ViewModels;

public partial class RecommendationsViewModel(
    IStockDataRecommendationService recommendationService,
    IAIRecommendationService aiRecommendationService,
    IAISettingsService aiSettingsService,
    IRecommendationOrderService recommendationOrderService,
    IRecommendationOrderDialogService orderDialogService,
    BuyViewModel buyViewModel,
    SellViewModel sellViewModel,
    TickersViewModel tickersViewModel,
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
    private AIInvestmentPlan _investmentPlan = new();

    [ObservableProperty]
    private bool _isPlanExpanded = true;

    [ObservableProperty]
    private string _selectedHorizonFilter = Constants.AllHorizonsFilter;

    [ObservableProperty]
    private decimal _totalEstimatedBuyValue;

    [ObservableProperty]
    private decimal _totalEstimatedSellValue;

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
    [NotifyCanExecuteChangedFor(nameof(AddRecommendationToOrderCommand))]
    private bool _isBusy;

    public bool IsNotBusy => !IsBusy;

    public bool HasInvestmentPlan => InvestmentPlan.HasContent;

    public string PlanToggleLabel => IsPlanExpanded ? "Collapse" : "Expand";

    public bool IsHorizonAllSelected => string.Equals(SelectedHorizonFilter, Constants.AllHorizonsFilter, StringComparison.Ordinal);

    public bool IsHorizonShortSelected => string.Equals(SelectedHorizonFilter, Constants.ShortTermHorizon, StringComparison.Ordinal);

    public bool IsHorizonMidSelected => string.Equals(SelectedHorizonFilter, Constants.MidTermHorizon, StringComparison.Ordinal);

    public bool IsHorizonLongSelected => string.Equals(SelectedHorizonFilter, Constants.LongTermHorizon, StringComparison.Ordinal);

    public bool HasEstimatedBuyValue => TotalEstimatedBuyValue > decimal.Zero;

    public bool HasEstimatedSellValue => TotalEstimatedSellValue > decimal.Zero;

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
        RecalculateEstimatedTotals();
    }

    partial void OnInvestmentPlanChanged(AIInvestmentPlan value)
    {
        OnPropertyChanged(nameof(HasInvestmentPlan));
    }

    partial void OnIsPlanExpandedChanged(bool value)
    {
        OnPropertyChanged(nameof(PlanToggleLabel));
    }

    partial void OnSelectedHorizonFilterChanged(string value)
    {
        OnPropertyChanged(nameof(IsHorizonAllSelected));
        OnPropertyChanged(nameof(IsHorizonShortSelected));
        OnPropertyChanged(nameof(IsHorizonMidSelected));
        OnPropertyChanged(nameof(IsHorizonLongSelected));
        FilteredRecommendations.Refresh();
        RecalculateEstimatedTotals();
    }

    partial void OnTotalEstimatedBuyValueChanged(decimal value)
    {
        OnPropertyChanged(nameof(HasEstimatedBuyValue));
    }

    partial void OnTotalEstimatedSellValueChanged(decimal value)
    {
        OnPropertyChanged(nameof(HasEstimatedSellValue));
    }

    partial void OnSearchTextChanged(string value)
    {
        FilteredRecommendations.Refresh();
        RecalculateEstimatedTotals();
    }

    [RelayCommand]
    private void ClearSearch()
    {
        SearchText = string.Empty;
    }

    [RelayCommand]
    private void TogglePlanExpanded()
    {
        IsPlanExpanded = !IsPlanExpanded;
    }

    [RelayCommand]
    private void SelectHorizonFilter(string? horizon)
    {
        if (!string.IsNullOrWhiteSpace(horizon))
        {
            SelectedHorizonFilter = horizon;
        }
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
            if (useAI)
            {
                var aiResult = await aiRecommendationService.GetRecommendationPlanAsync(AmountToInvest);
                InvestmentPlan = aiResult.Plan;
                IsPlanExpanded = aiResult.Plan.HasContent;
                SelectedHorizonFilter = Constants.AllHorizonsFilter;
                Recommendations = new ObservableCollection<Recommendation>(Map(aiResult.Recommendations));
                Status = aiResult.Recommendations.Count == 0
                    ? Messages.NoRecommendationsGenerated
                    : Messages.GeneratedRecommendations(aiResult.Recommendations.Count);
            }
            else
            {
                var recommendation = (await recommendationService.GetAssetRecommendationAsync(AmountToInvest)).ToList();
                InvestmentPlan = new AIInvestmentPlan();
                SelectedHorizonFilter = Constants.AllHorizonsFilter;
                Recommendations = new ObservableCollection<Recommendation>(Map(recommendation));
                Status = recommendation.Count == 0
                    ? Messages.NoRecommendationsGenerated
                    : Messages.GeneratedRecommendations(recommendation.Count);
            }
        }
        catch (HttpRequestException e) when (
            SelectedRecommendationType == RecommendationType.AI &&
            e.StatusCode == HttpStatusCode.TooManyRequests)
        {
            logger.LogWarning(e, Messages.AIRateLimitFallbackLog);
            Status = Messages.AIRateLimitFallingBack;
            var fallbackRecommendation = (await recommendationService.GetAssetRecommendationAsync(AmountToInvest)).ToList();
            InvestmentPlan = new AIInvestmentPlan();
            SelectedHorizonFilter = Constants.AllHorizonsFilter;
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

    [RelayCommand(CanExecute = nameof(IsNotBusy))]
    private async Task AddRecommendationToOrderAsync(Recommendation? recommendation)
    {
        if (recommendation == null || recommendation.IsOrderAdded)
        {
            return;
        }
        try
        {
            IsBusy = true;
            var draft = await recommendationOrderService.PrepareOrderDraftAsync(
                recommendation.Ticker,
                recommendation.Action,
                recommendation.Qty,
                recommendation.CurrentPrice);
            var confirmedRequest = orderDialogService.ShowOrderDialog(draft, recommendation.Horizon);
            if (confirmedRequest == null)
            {
                return;
            }
            var result = await recommendationOrderService.ExecuteOrderAsync(confirmedRequest);
            if (result.TickerAdded)
            {
                await tickersViewModel.ReloadTickersAsync();
            }
            if (string.Equals(result.Action, Constants.SellAction, StringComparison.OrdinalIgnoreCase))
            {
                await sellViewModel.InitializeAsync();
            }
            else
            {
                await buyViewModel.InitializeAsync();
            }
            recommendation.IsOrderAdded = true;
            recommendation.AddedOrderSummary = Messages.AddedOrderSummary(result.Action, result.Qty, result.Ticker, result.Price);
            Status = result.TickerAdded
                ? Messages.RecommendationOrderAddedWithTicker(result.Action, result.Qty, result.Ticker, result.Price)
                : Messages.RecommendationOrderAdded(result.Action, result.Qty, result.Ticker, result.Price);
        }
        catch (Exception e)
        {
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
            RiskPercent = assetRecommendation.RiskPercent,
            Horizon = assetRecommendation.Horizon,
            NextStep = assetRecommendation.NextStep,
            CurrentPrice = assetRecommendation.CurrentPrice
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
        if (item is not Recommendation rec)
        {
            return false;
        }
        if (!string.Equals(SelectedHorizonFilter, Constants.AllHorizonsFilter, StringComparison.OrdinalIgnoreCase) &&
            !string.Equals(rec.Horizon, SelectedHorizonFilter, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }
        if (string.IsNullOrWhiteSpace(SearchText))
        {
            return true;
        }
        var query = SearchText.Trim();
        return rec.Ticker.Contains(query, StringComparison.OrdinalIgnoreCase) ||
               rec.Action.Contains(query, StringComparison.OrdinalIgnoreCase) ||
               rec.Reason.Contains(query, StringComparison.OrdinalIgnoreCase) ||
               (!string.IsNullOrWhiteSpace(rec.Horizon) && rec.Horizon.Contains(query, StringComparison.OrdinalIgnoreCase)) ||
               (!string.IsNullOrWhiteSpace(rec.NextStep) && rec.NextStep.Contains(query, StringComparison.OrdinalIgnoreCase));
    }

    private void RecalculateEstimatedTotals()
    {
        var visible = FilteredRecommendations.Cast<Recommendation>().ToList();
        TotalEstimatedBuyValue = Math.Round(
            visible.Where(r => r.IsBuyAction).Sum(r => r.EstimatedTotal ?? decimal.Zero),
            2,
            MidpointRounding.ToEven);
        TotalEstimatedSellValue = Math.Round(
            visible.Where(r => r.IsSellAction).Sum(r => r.EstimatedTotal ?? decimal.Zero),
            2,
            MidpointRounding.ToEven);
    }
}
