using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FundMarket.Core;
using FundMarket.Core.Models;
using Microsoft.Extensions.Logging;

namespace FundMarket.Desktop.ViewModels;

public partial class AISettingsViewModel(
    IAISettingsService aiSettingsService,
    IAIRecommendationService aiRecommendationService,
    IAIProviderFactory aiProviderFactory,
    ILogger<AISettingsViewModel> logger)
    : BaseViewModel(logger)
{
    private readonly Dictionary<string, IReadOnlyList<string>> _modelsByProvider = aiProviderFactory
        .GetProviders()
        .ToDictionary(provider => provider.Name, provider => provider.Models, StringComparer.OrdinalIgnoreCase);

    public ObservableCollection<string> Providers { get; } =
        new(aiProviderFactory.GetProviders().Select(provider => provider.Name));

    public ObservableCollection<string> Models { get; } = [];

    [ObservableProperty]
    private string _selectedProvider = string.Empty;

    [ObservableProperty]
    private string _apiKey = string.Empty;

    [ObservableProperty]
    private string _selectedModel = string.Empty;

    [ObservableProperty]
    private decimal _riskTolerancePercent;

    [ObservableProperty]
    private string _status = string.Empty;

    [ObservableProperty]
    private bool _isStatusError;

    [ObservableProperty]
    private bool _isApiKeyVisible;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsNotBusy))]
    [NotifyCanExecuteChangedFor(nameof(SaveAISettingsCommand))]
    [NotifyCanExecuteChangedFor(nameof(TestModelConnectionCommand))]
    private bool _isBusy;

    public bool IsNotBusy => !IsBusy;

    partial void OnSelectedProviderChanged(string value)
    {
        RefreshModels(value, preferredModel: null);
    }

    public async Task InitializeAsync()
    {
        try
        {
            await aiSettingsService.LoadAsync();
            LoadFromService();
            IsStatusError = false;
            Status = Messages.AISettingsLoaded;
        }
        catch (Exception e)
        {
            IsStatusError = true;
            Status = Messages.AISettingsLoadFailed;
            HandleError(e);
        }
    }

    [RelayCommand(CanExecute = nameof(IsNotBusy))]
    private async Task SaveAISettingsAsync()
    {
        try
        {
            IsBusy = true;
            IsStatusError = false;
            Status = Messages.SavingAISettings;
            var snapshot = BuildValidatedSettings(requireApiKey: false);
            var settings = aiSettingsService.Settings;
            settings.Provider = snapshot.Provider;
            settings.ApiKey = snapshot.ApiKey;
            settings.Model = snapshot.Model;
            settings.RiskTolerancePercent = snapshot.RiskTolerancePercent;
            await aiSettingsService.SaveAsync();
            Status = Messages.AISettingsSaved;
        }
        catch (Exception e)
        {
            IsStatusError = true;
            Status = Messages.AISettingsSaveFailed;
            HandleError(e);
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand(CanExecute = nameof(IsNotBusy))]
    private async Task TestModelConnectionAsync()
    {
        try
        {
            IsBusy = true;
            IsStatusError = false;
            Status = Messages.TestingModelConnection;
            var snapshot = BuildValidatedSettings(requireApiKey: true);
            await aiRecommendationService.TestModelConnectionAsync(snapshot);
            Status = Messages.ConnectedToProvider(snapshot.Provider, snapshot.Model);
        }
        catch (Exception e)
        {
            IsStatusError = true;
            Status = Messages.ModelConnectionFailed;
            HandleError(e);
        }
        finally
        {
            IsBusy = false;
        }
    }

    private AIRecommendationSettings BuildValidatedSettings(bool requireApiKey)
    {
        var provider = SelectedProvider.Trim();
        var model = SelectedModel.Trim();
        var apiKey = ApiKey.Trim();
        if (string.IsNullOrWhiteSpace(provider))
        {
            throw new InvalidOperationException(Messages.SelectAIProviderRequired);
        }
        if (string.IsNullOrWhiteSpace(model))
        {
            throw new InvalidOperationException(Messages.SelectOrEnterAIModelRequired);
        }
        if (requireApiKey && string.IsNullOrWhiteSpace(apiKey))
        {
            throw new InvalidOperationException(Messages.ApiKeyRequiredForTest);
        }
        if (RiskTolerancePercent is < Constants.MinRiskTolerancePercent or > Constants.MaxRiskTolerancePercent)
        {
            throw new InvalidOperationException(Messages.RiskToleranceOutOfRange);
        }
        return new AIRecommendationSettings
        {
            Provider = provider,
            Model = model,
            ApiKey = apiKey,
            RiskTolerancePercent = RiskTolerancePercent
        };
    }

    private void LoadFromService()
    {
        var settings = aiSettingsService.Settings;
        var matchedProvider = Providers.FirstOrDefault(
            provider => string.Equals(provider, settings.Provider, StringComparison.OrdinalIgnoreCase));
        SelectedProvider = matchedProvider
            ?? Providers.FirstOrDefault()
            ?? AIProviderNames.OpenAI;
        RefreshModels(SelectedProvider, settings.Model);
        ApiKey = settings.ApiKey;
        RiskTolerancePercent = settings.RiskTolerancePercent;
    }

    private void RefreshModels(string provider, string? preferredModel)
    {
        Models.Clear();
        if (!string.IsNullOrWhiteSpace(provider) &&
            _modelsByProvider.TryGetValue(provider, out var providerModels))
        {
            foreach (var model in providerModels)
            {
                Models.Add(model);
            }
        }
        var trimmedPreferred = preferredModel?.Trim();
        if (!string.IsNullOrWhiteSpace(trimmedPreferred))
        {
            if (!Models.Any(model => string.Equals(model, trimmedPreferred, StringComparison.OrdinalIgnoreCase)))
            {
                Models.Add(trimmedPreferred);
            }
            SelectedModel = trimmedPreferred;
            return;
        }
        SelectedModel = Models.FirstOrDefault() ?? string.Empty;
    }
}
