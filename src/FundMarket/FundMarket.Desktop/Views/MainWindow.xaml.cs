using FundMarket.Desktop.Helpers;
using FundMarket.Desktop.ViewModels;

namespace FundMarket.Desktop.Views;

public partial class MainWindow
{
    public MainWindow(MainViewModel vm)
    {
        InitializeComponent();
        DataContext = vm;
        SourceInitialized += (_, _) => WindowTitleBarHelper.ApplyDarkTitleBar(this);
        Loaded += async (_, _) =>
        {
            await vm.InitializeAsync();
        };
    }
}