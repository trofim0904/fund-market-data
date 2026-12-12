using FundMarket.Core.Models;

namespace FundMarket.Desktop.Services;

public interface IRecommendationOrderDialogService
{
    RecommendationOrderRequest? ShowOrderDialog(RecommendationOrderDraft draft, string? horizon = null);
}
