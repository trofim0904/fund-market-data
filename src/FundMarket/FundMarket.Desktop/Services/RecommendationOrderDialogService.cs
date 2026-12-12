using System.Windows;
using FundMarket.Core.Models;
using FundMarket.Desktop.ViewModels;
using FundMarket.Desktop.Views;

namespace FundMarket.Desktop.Services;

public class RecommendationOrderDialogService : IRecommendationOrderDialogService
{
    public RecommendationOrderRequest? ShowOrderDialog(RecommendationOrderDraft draft, string? horizon = null)
    {
        var viewModel = new RecommendationOrderDialogViewModel(draft, horizon);
        var dialog = new RecommendationOrderDialog(viewModel);
        var mainWindow = Application.Current?.MainWindow;
        if (mainWindow != null && mainWindow.IsLoaded)
        {
            dialog.Owner = mainWindow;
        }
        return dialog.ShowDialog() == true ? dialog.ConfirmedRequest : null;
    }
}
