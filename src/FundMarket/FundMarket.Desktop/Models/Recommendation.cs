using CommunityToolkit.Mvvm.ComponentModel;

namespace FundMarket.Desktop.Models;

public partial class Recommendation : ObservableObject
{
    [ObservableProperty]
    private string _ticker = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(EstimatedTotal))]
    private decimal _qty;

    [ObservableProperty]
    private string _reason = string.Empty;

    [ObservableProperty]
    private bool _newAsset;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsBuyAction))]
    [NotifyPropertyChangedFor(nameof(IsSellAction))]
    [NotifyPropertyChangedFor(nameof(OrderActionLabel))]
    private string _action = Constants.BuyAction;

    [ObservableProperty]
    private decimal? _riskPercent;

    [ObservableProperty]
    private string? _horizon;

    [ObservableProperty]
    private string? _nextStep;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(EstimatedTotal))]
    private decimal? _currentPrice;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanAddOrder))]
    [NotifyPropertyChangedFor(nameof(OrderActionLabel))]
    private bool _isOrderAdded;

    [ObservableProperty]
    private string _addedOrderSummary = string.Empty;

    public decimal? EstimatedTotal =>
        CurrentPrice.HasValue
            ? Math.Round(Qty * CurrentPrice.Value, 2, MidpointRounding.ToEven)
            : null;

    public bool IsBuyAction => !IsSellAction;

    public bool IsSellAction => string.Equals(Action, Constants.SellAction, StringComparison.OrdinalIgnoreCase);

    public bool CanAddOrder => !IsOrderAdded;

    public string OrderActionLabel => IsOrderAdded
        ? Messages.OrderAddedBadge
        : IsSellAction
            ? Messages.AddToSellLabel
            : Messages.AddToBuyLabel;
}
