This is a C#/.NET application for tracking and analyzing stock market data. The solution is composed of several projects, each with a specific responsibility.

### Architecture

The application follows a layered architecture:

-   **`FundMarket.Desktop`**: The presentation layer, a WPF application that provides the user interface. It uses dependency injection to resolve services. The main window is `MainWindow` and its view model is `MainViewModel` (composing `TickersViewModel`, `BuyViewModel`, `SellViewModel`, `BoughtAssetsViewModel`, `AISettingsViewModel`, and `RecommendationsViewModel`), with modal order confirmation via `RecommendationOrderDialog` (`IRecommendationOrderDialogService`).
-   **`FundMarket.ConsoleApp`**: A console application, primarily for testing and debugging.
-   **`FundMarket.Core`**: The business logic layer.
    -   `IStockService` (`StockDataService`): Manages stock data, including tickers, buy/sell orders, and portfolio summaries.
    -   `IStockDataRecommendationService` (`StockDataRecommendationService`): Provides recommendations for asset purchases based on a target allocation, enriched with current price estimates.
    -   `IAIRecommendationService` (`AIRecommendationService`): Generates AI-backed buy/sell portfolio recommendations and multi-horizon investment plans (`GetRecommendationPlanAsync` returning `AIRecommendationResult` with `AIInvestmentPlan`, normalized `Horizon`, `NextStep`, and enriched `CurrentPrice`) via `IAIProviderFactory` (`AIProviderFactory`) and provider clients (`OpenAIProviderClient`, `GeminiAIProviderClient`, `AnthropicAIProviderClient`).
    -   `IRecommendationOrderService` (`RecommendationOrderService`): Prepares price-resolved order drafts and persists confirmed recommendation Buy/Sell orders (optionally adding missing tickers for Buy orders).
-   **`FundMarket.Database`**: The data access layer. It uses Entity Framework Core with a SQLite database (`StockMarket.db`). The `UnitOfWork` and Repository patterns abstract data access, and `DatabaseInitializer` ensures the SQLite schema (including `AISettings`) is created and migrated on startup.
-   **`FundMarket.Reader`**: A layer for fetching data from external sources.
    -   `IAssetReader` (`FinnhubStockReader`): Fetches stock data from the Finnhub API. An API key is required and is read from the `FinnhubStockApiKey` environment variable.
    -   `CachedAssetReader`: Decorates `FinnhubStockReader` with a thread-safe in-memory TTL price cache and single-flight deduplication of concurrent requests. It is registered as both `IAssetReader` and `IAssetPriceCache` (`Invalidate`/`Clear`/`GetLastUpdated`) so the UI can force-refresh live prices.
-   **`FundMarket.Core.Tests`**: xUnit tests for AI multi-horizon response parsing/fallbacks, default recommendation pricing, and recommendation-to-order creation logic (no live API or DB calls).
-   **`FundMarket.Reader.Tests`**: xUnit tests for the price caching layer and its settings (no live Finnhub calls).

### Key Concepts

-   **Tickers**: These are the stock symbols (e.g., "AAPL", "GOOG"). They are stored in the database and have an "expected percent" which is used for portfolio balancing.
-   **Purchases and Sales**: All buy and sell orders are stored in the database.
-   **Recommendations**: Supports both target-allocation (`StockDataRecommendationService`) and AI-backed (`AIRecommendationService`) recommendations. AI mode produces a structured multi-horizon `AIInvestmentPlan` (`PortfolioAssessment`, `ShortTermIdeas`, `MidTermIdeas`, `LongTermIdeas`, `NextSteps`, `KeyRisks`) and per-row `Horizon` (`Short`/`Mid`/`Long`) and `NextStep` guidance. Both modes surface `CurrentPrice`, `EstimatedTotal`, horizon filtering, and one-click `+ Buy` / `+ Sell` order creation via `RecommendationOrderDialog` and `IRecommendationOrderService`.
-   **AI Settings**: Persisted in the SQLite `AISettings` table via `IAISettingsService` (`DbAISettingsService`).
-   **Price Cache**: Quotes are cached per normalized ticker for `FinnhubPriceCacheTtlSeconds` seconds (default 180, `0` disables caching). Only successful, non-zero prices are cached. **Refresh Prices** (Tickers) and **Force Refresh** (Totals) clear the cache.

### Coding Style

-   Do not add empty lines inside method bodies. Keep statements inside methods compact without blank separator lines.

### Development Workflow

-   **Building**: The solution can be built using Visual Studio or the `dotnet build` command.
-   **Testing**: Run `dotnet test src/FundMarket/FundMarket.sln`.
-   **Database**: The application uses a SQLite database named `StockMarket.db`. This file will be created and initialized in the output directory on startup.
-   **API Key**: To run the application, you need a Finnhub API key. You must set the `FinnhubStockApiKey` environment variable to your key.

### Important Files

-   `src/FundMarket/FundMarket.Desktop/App.xaml.cs`: The entry point for the WPF application, where services and database initialization are configured.
-   `src/FundMarket/FundMarket.Core/IStockService.cs`: Defines the contract for managing stock data.
-   `src/FundMarket/FundMarket.Core/IStockDataRecommendationService.cs`: Defines the contract for target-allocation recommendations.
-   `src/FundMarket/FundMarket.Core/IAIRecommendationService.cs`: Defines the contract for AI-backed recommendations, multi-horizon plans, and provider connection tests.
-   `src/FundMarket/FundMarket.Core/IRecommendationOrderService.cs` & `RecommendationOrderService.cs`: Prepares and executes Buy/Sell orders from recommendations.
-   `src/FundMarket/FundMarket.Desktop/ViewModels/RecommendationsViewModel.cs` & `Views/RecommendationOrderDialog.xaml`: Manages recommendation filtering, multi-horizon AI plan display, and quick order confirmation.
-   `src/FundMarket/FundMarket.Database/StockMarketContext.cs` & `DatabaseInitializer.cs`: The Entity Framework `DbContext` and startup schema initializer.
-   `src/FundMarket/FundMarket.Reader/Logic/FinnhubStockReader.cs`: The implementation for fetching data from Finnhub.
-   `src/FundMarket/FundMarket.Reader/Logic/CachedAssetReader.cs`: The in-memory price cache decorator for `IAssetReader`.

### How to run the project

To run the project, you need to set the `FinnhubStockApiKey` environment variable and then run the `FundMarket.Desktop` project.

```powershell
$env:FinnhubStockApiKey = "YOUR_API_KEY"
dotnet run --project src/FundMarket/FundMarket.Desktop/FundMarket.Desktop.csproj
```
