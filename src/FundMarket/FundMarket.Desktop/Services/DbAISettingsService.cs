using FundMarket.Core;
using FundMarket.Core.Models;
using FundMarket.Database;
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
