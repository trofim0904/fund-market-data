using System.Windows;
using FundMarket.Core.Models;
using FundMarket.Desktop.Helpers;
using FundMarket.Desktop.ViewModels;

namespace FundMarket.Desktop.Views;

public partial class RecommendationOrderDialog
{
    private readonly RecommendationOrderDialogViewModel _viewModel;

    public RecommendationOrderDialog(RecommendationOrderDialogViewModel viewModel)
    {
        InitializeComponent();
        _viewModel = viewModel;
        DataContext = viewModel;
        SourceInitialized += (_, _) => WindowTitleBarHelper.ApplyDarkTitleBar(this);
    }

    public RecommendationOrderRequest? ConfirmedRequest { get; private set; }

    private void OnConfirmClick(object sender, RoutedEventArgs e)
    {
        if (!_viewModel.TryBuildRequest(out var request))
        {
            return;
        }
        ConfirmedRequest = request;
        DialogResult = true;
    }

    private void OnCancelClick(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
    }
}
