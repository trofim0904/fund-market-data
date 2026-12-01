using System.Net.Http;
using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using Microsoft.Extensions.Logging;

namespace FundMarket.Desktop.ViewModels;

public abstract class BaseViewModel(ILogger logger) : ObservableObject
{
    protected void HandleError(Exception ex)
    {
        logger.LogError(ex, Messages.GenericErrorOccurredLog);
        var userMessage = ex is InvalidOperationException or ArgumentException or HttpRequestException
            ? ex.Message
            : Messages.GenericErrorMessage;
        MessageBox.Show(
            userMessage,
            Messages.ApplicationErrorTitle, MessageBoxButton.OK, MessageBoxImage.Error);
    }
}
