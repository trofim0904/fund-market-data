using FundMarket.Core;
using FundMarket.Core.Models;
using FundMarket.Database;
using FundMarket.Database.Models;
using Microsoft.Extensions.Logging;

namespace FundMarket.Desktop.Services;

public class DbAISettingsService(IUnitOfWork unitOfWork, ILogger<DbAISettingsService> logger)
    : IAISettingsService
{
    public AIRecommendationSettings Settings { get; private set; } = new();

    public Task LoadAsync()
    {
        try
        {
            var entity = unitOfWork.AISettingsRepository
                .Get(settings => settings.Id == Constants.AISettingsSingletonId)
                .FirstOrDefault();
            Settings = entity?.ToModel() ?? new AIRecommendationSettings();
            return Task.CompletedTask;
        }
        catch (Exception ex)
        {
            logger.LogError(ex, Messages.AISettingsLoadFailedLog);
            throw;
        }
    }

    public async Task SaveAsync()
    {
        try
        {
            var entity = unitOfWork.AISettingsRepository
                .Get(settings => settings.Id == Constants.AISettingsSingletonId)
                .FirstOrDefault();
            if (entity == null)
            {
                unitOfWork.AISettingsRepository.Insert(AISettingsMappingExtensions.FromModel(Settings));
            }
            else
            {
                entity.Apply(Settings);
                unitOfWork.AISettingsRepository.Update(entity);
            }
            await unitOfWork.SaveChangesAsync();
        }
        catch (Exception ex)
        {
            logger.LogError(ex, Messages.AISettingsSaveFailedLog);
            throw;
        }
    }
}

internal static class AISettingsMappingExtensions
{
    public static AIRecommendationSettings ToModel(this AISettings entity)
    {
        return new AIRecommendationSettings
        {
            Provider = string.IsNullOrWhiteSpace(entity.Provider) ? AIProviderNames.OpenAI : entity.Provider.Trim(),
            ApiKey = entity.ApiKey,
            Model = entity.Model,
            RiskTolerancePercent = entity.RiskTolerancePercent
        };
    }

    public static AISettings FromModel(AIRecommendationSettings settings)
    {
        return new AISettings
        {
            Id = Constants.AISettingsSingletonId,
            Provider = string.IsNullOrWhiteSpace(settings.Provider) ? AIProviderNames.OpenAI : settings.Provider.Trim(),
            ApiKey = settings.ApiKey.Trim(),
            Model = settings.Model.Trim(),
            RiskTolerancePercent = settings.RiskTolerancePercent
        };
    }

    public static void Apply(this AISettings entity, AIRecommendationSettings settings)
    {
        entity.Provider = string.IsNullOrWhiteSpace(settings.Provider) ? AIProviderNames.OpenAI : settings.Provider.Trim();
        entity.ApiKey = settings.ApiKey.Trim();
        entity.Model = settings.Model.Trim();
        entity.RiskTolerancePercent = settings.RiskTolerancePercent;
    }
}
