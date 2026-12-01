using CommunityToolkit.Mvvm.ComponentModel;
using Microsoft.Extensions.Logging;

namespace FundMarket.Desktop.ViewModels;

public partial class MainViewModel(
    ILogger<MainViewModel> logger,
    TickersViewModel tickersViewModel,
    BoughtAssetsViewModel boughtAssetsViewModel,
    RecommendationsViewModel recommendationsViewModel,
    AISettingsViewModel aiSettingsViewModel,
    BuyViewModel buyViewModel,
    SellViewModel sellViewModel) : BaseViewModel(logger)
{
    [ObservableProperty]
    private TickersViewModel _tickersViewModel = tickersViewModel;
    [ObservableProperty]
    private BoughtAssetsViewModel _boughtAssetsViewModel = boughtAssetsViewModel;
    [ObservableProperty]
    private RecommendationsViewModel _recommendationsViewModel = recommendationsViewModel;
    private AISettingsViewModel _aiSettingsViewModel = aiSettingsViewModel;
    public AISettingsViewModel AISettingsViewModel
    {
        get => _aiSettingsViewModel;
        set => SetProperty(ref _aiSettingsViewModel, value);
    }
    [ObservableProperty]
    private BuyViewModel _buyViewModel = buyViewModel;
    [ObservableProperty]
    private SellViewModel _sellViewModel = sellViewModel;

    public virtual async Task InitializeAsync()
    {
        try
        {
            await TickersViewModel.ReloadTickersAsync();
            await AISettingsViewModel.InitializeAsync();
            await BuyViewModel.InitializeAsync();
            await SellViewModel.InitializeAsync();
        }
        catch (Exception e)
        {
            HandleError(e);
        }
    }
}
