using System.IO;
using System.Net.Http;
using System.Windows;
using FundMarket.Core;
using FundMarket.Core.Providers;
using FundMarket.Database;
using FundMarket.Desktop.Services;
using FundMarket.Desktop.ViewModels;
using FundMarket.Desktop.Views;
using FundMarket.Reader.Logic;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace FundMarket.Desktop;

/// <summary>
/// Interaction logic for App.xaml
/// </summary>
public partial class App
{
    public static ServiceProvider Services { get; private set; } = null!;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        var services = new ServiceCollection();
        var dbPath = Path.Combine(AppContext.BaseDirectory, Constants.DatabaseFileName);
        services.AddDbContext<StockMarketContext>(options => options.UseSqlite($"Data Source={dbPath}"));
        services.AddScoped<IUnitOfWork, UnitOfWork>();
        services.AddScoped<IStockService, StockDataService>();
        services.AddScoped<IStockDataRecommendationService, StockDataRecommendationService>();
        services.AddScoped<IAIProviderClient, OpenAIProviderClient>();
        services.AddScoped<IAIProviderClient, GeminiAIProviderClient>();
        services.AddScoped<IAIProviderClient, AnthropicAIProviderClient>();
        services.AddScoped<IAIProviderFactory, AIProviderFactory>();
        services.AddScoped<IAIRecommendationService, AIRecommendationService>();
        services.AddScoped<IRecommendationOrderService, RecommendationOrderService>();
        services.AddSingleton<IRecommendationOrderDialogService, RecommendationOrderDialogService>();
        services.AddSingleton<TickerCsvExporter>();
        services.AddSingleton(_ => new FinnhubStockReader(Environment.GetEnvironmentVariable(Constants.FinnhubApiKeyEnvVar)));
        services.AddSingleton(sp => new CachedAssetReader(sp.GetRequiredService<FinnhubStockReader>(),
            PriceCacheSettings.ResolveTimeToLive(Environment.GetEnvironmentVariable(Constants.PriceCacheTtlSecondsEnvVar))));
        services.AddSingleton<IAssetReader>(sp => sp.GetRequiredService<CachedAssetReader>());
        services.AddSingleton<IAssetPriceCache>(sp => sp.GetRequiredService<CachedAssetReader>());
        services.AddSingleton<HttpClient>(_ => new HttpClient
        {
            Timeout = TimeSpan.FromSeconds(Constants.HttpClientTimeoutSeconds)
        });
        services.AddScoped<IAISettingsService, DbAISettingsService>();
        // Logger setup
        services.AddLogging(builder =>
        {
            builder.ClearProviders();
            builder.AddConsole();
            builder.AddFile(options =>
            {
                options.FileName = Constants.LogFileName;
                options.LogDirectory = Path.Combine(AppContext.BaseDirectory, Constants.LogsDirectoryName);
            });
            builder.SetMinimumLevel(LogLevel.Information);
        });
        // Register ViewModels + Views
        services.AddSingleton<MainViewModel>();
        services.AddSingleton<TickersViewModel>();
        services.AddSingleton<BoughtAssetsViewModel>();
        services.AddSingleton<RecommendationsViewModel>();
        services.AddSingleton<AISettingsViewModel>();
        services.AddSingleton<BuyViewModel>();
        services.AddSingleton<SellViewModel>();
        services.AddSingleton<MainWindow>();
        Services = services.BuildServiceProvider();
        using (var initScope = Services.CreateScope())
        {
            var dbContext = initScope.ServiceProvider.GetRequiredService<StockMarketContext>();
            DatabaseInitializer.EnsureInitialized(dbContext);
        }
        var mainWindow = Services.GetRequiredService<MainWindow>();
        var mainWindowViewModel = Services.GetRequiredService<MainViewModel>();
        mainWindow.DataContext = mainWindowViewModel;
        mainWindow.Show();
    }
}
