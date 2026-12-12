using CommunityToolkit.Mvvm.ComponentModel;
using FundMarket.Core.Models;

namespace FundMarket.Desktop.ViewModels;

public partial class RecommendationOrderDialogViewModel : ObservableObject
{
    public RecommendationOrderDialogViewModel(RecommendationOrderDraft draft, string? horizon = null)
    {
        Ticker = draft.Ticker;
        Action = draft.Action;
        Horizon = string.IsNullOrWhiteSpace(horizon) ? null : horizon.Trim();
        _qty = draft.Qty;
        _price = draft.Price;
        _date = draft.Date;
        TickerExists = draft.TickerExists;
        _addTickerIfMissing = !draft.TickerExists && IsBuyAction;
    }

    public string Ticker { get; }

    public string Action { get; }

    public string? Horizon { get; }

    public bool TickerExists { get; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(EstimatedTotal))]
    private decimal _qty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(EstimatedTotal))]
    private decimal _price;

    [ObservableProperty]
    private DateTime _date;

    [ObservableProperty]
    private bool _addTickerIfMissing;

    [ObservableProperty]
    private string _validationError = string.Empty;

    public decimal EstimatedTotal => Math.Round(Qty * Price, 2, MidpointRounding.ToEven);

    public bool IsBuyAction => !IsSellAction;

    public bool IsSellAction => string.Equals(Action, Constants.SellAction, StringComparison.OrdinalIgnoreCase);

    public string DialogTitle => IsSellAction ? Messages.ConfirmSellOrderTitle : Messages.ConfirmBuyOrderTitle;

    public string ActionBadgeText => Action.ToUpperInvariant();

    public string ConfirmButtonText => IsSellAction ? "Add to Sell" : "Add to Buy";

    public bool ShowAddTickerOption => IsBuyAction && !TickerExists;

    public bool ShowMissingSellWarning => IsSellAction && !TickerExists;

    public bool CanConfirm => !ShowMissingSellWarning;

    public string AddTickerLabel => Messages.AddTickerPrompt(Ticker);

    public bool TryBuildRequest(out RecommendationOrderRequest? request)
    {
        if (ShowMissingSellWarning)
        {
            ValidationError = Messages.CannotSellUnaddedTicker;
            request = null;
            return false;
        }
        if (Qty <= decimal.Zero)
        {
            ValidationError = Core.Messages.QuantityMustBePositive;
            request = null;
            return false;
        }
        if (Price < decimal.Zero)
        {
            ValidationError = Core.Messages.PriceCannotBeNegative;
            request = null;
            return false;
        }
        if (ShowAddTickerOption && !AddTickerIfMissing)
        {
            ValidationError = Messages.AddTickerBeforeBuyRequired;
            request = null;
            return false;
        }
        ValidationError = string.Empty;
        request = new RecommendationOrderRequest(Ticker, Action, Qty, Price, Date, AddTickerIfMissing);
        return true;
    }
}
