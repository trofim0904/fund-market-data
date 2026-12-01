using System.Collections.ObjectModel;
using System.Net;
using System.Net.Http;
using System.Windows;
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

    [ObservableProperty]
    private decimal _amountToInvest = decimal.Zero;

    [ObservableProperty]
    private ObservableCollection<Recommendation> _recommendations = [];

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
}
