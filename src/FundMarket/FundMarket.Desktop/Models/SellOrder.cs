using CommunityToolkit.Mvvm.ComponentModel;

namespace FundMarket.Desktop.Models;

public partial class SellOrder : ObservableObject
{
    [ObservableProperty]
    private Guid _id;

    [ObservableProperty]
    private string _asset = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Total))]
    private decimal _qty = decimal.One;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Total))]
    private decimal _price = decimal.Zero;

    public decimal Total => Math.Round(Qty * Price, 2, MidpointRounding.ToEven);

    [ObservableProperty]
    private DateTime _date = DateTime.Now;

    [ObservableProperty]
    private string _status = string.Empty;
}