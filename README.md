# Fund Market Data  
**Read & Analyze Fund Market Data**

## Overview  
`fund-market-data` is a .NET / WPF desktop application and library suite for tracking stock portfolios, recording buy/sell transactions, analyzing current valuations, and generating portfolio allocation recommendations.

---

## Solution Structure  
The solution (`src/FundMarket/FundMarket.sln`) is organized into seven layered projects:

1. **`FundMarket.Desktop`**
   - WPF desktop UI using MVVM (`CommunityToolkit.Mvvm`) and dependency injection.
   - Manages Tickers, Purchases, Sales, Totals, AI Setup, and Recommendations (including multi-horizon AI investment plans and quick-order confirmation dialogs).
2. **`FundMarket.Core`**
   - Business logic for portfolio calculations, CSV export, target-allocation recommendations, multi-horizon AI recommendations (OpenAI, Gemini, Anthropic), and recommendation-to-order creation (`RecommendationOrderService`).
3. **`FundMarket.Database`**
   - EF Core + SQLite (`StockMarket.db`) data access layer with Unit of Work, Repository pattern, and automatic schema initialization.
4. **`FundMarket.Reader`**
   - External market quote reader (`FinnhubStockReader`) backed by the Finnhub API and decorated by `CachedAssetReader` for thread-safe in-memory TTL price caching (`FinnhubPriceCacheTtlSeconds`, default `180`, `0` disables caching).
5. **`FundMarket.ConsoleApp`**
   - Lightweight console harness for local testing and debugging.
6. **`FundMarket.Core.Tests`**
   - xUnit test suite covering multi-horizon AI recommendation parsing/fallbacks, default recommendation pricing, and recommendation-to-order creation.
7. **`FundMarket.Reader.Tests`**
   - xUnit test suite covering the in-memory price cache (`CachedAssetReader`) and TTL settings.

---

## AI Recommendations

The WPF desktop app supports AI-backed portfolio recommendations across multiple providers.

### What is included

- **AI Setup** tab for configuring:
  - **Provider**: `OpenAI`, `Gemini`, or `Anthropic`
  - **Model**: preset models per provider or any custom model ID
  - **API Key**: masked input with a show/hide toggle
  - **Risk Tolerance (%)**: validated `0`–`100` range influencing strategy, sizing, and risk scores
  - **Test Model** connection check (without overwriting unsaved settings) and **Save AI Settings**
- **Recommendation Type** selector (`Default` vs `AI`) on the **Recommendations** tab
- **AI** recommendation mode using the active tickers, current prices, purchases, sales, and portfolio summary, with automatic fallback to default recommendations when rate-limited (HTTP 429)
- **AI Multi-Horizon Investment Plan** collapsible panel showing **Portfolio Assessment**, **Short-Term Ideas**, **Mid-Term Ideas**, **Long-Term Ideas**, **Actionable Next Steps**, and **Key Risks to Monitor**
- **Horizon Filtering & Totals**: segmented horizon filter (`All`, `Short`, `Mid`, `Long`), text search across ticker/action/reason/horizon/next step, and live `EST. BUY` / `EST. SELL` order value summaries
- Recommendation columns for **Action** (`Buy`/`Sell`), **Tag** (`NEW`/`EXISTING`), **Horizon** (`Short`/`Mid`/`Long`), **Ticker**, **Qty**, **Price**, **Est. Total**, **Risk %**, **Rationale & Next Step**, and **Order** (`+ Buy` / `+ Sell` / `✓ Added`)
- **One-Click Order Creation**: clicking **+ Buy** or **+ Sell** on any recommendation opens an editable confirmation dialog (quantity, unit price, date, and optional automatic ticker creation for new Buy symbols), saves the order to SQLite, and refreshes **Purchases**, **Sales**, and **Tickers** views immediately

### Running Tests

Run all unit tests across the solution (no live Finnhub or AI API calls required):

```powershell
dotnet test src/FundMarket/FundMarket.sln
```

### Local settings storage

All application tables (`Tickers`, `AssetPurchases`, `AssetSales`, and `AISettings`) are stored in the SQLite database (`StockMarket.db`) and are created and migrated automatically on startup by `DatabaseInitializer`.

### Run the desktop app

Set the Finnhub API key and run the WPF project directly or via the start script:

```powershell
$env:FinnhubStockApiKey = "YOUR_API_KEY"
dotnet run --project src/FundMarket/FundMarket.Desktop/FundMarket.Desktop.csproj
```

Or using `tools\start-app.cmd` (optionally passing your Finnhub API key as an argument):

```cmd
tools\start-app.cmd YOUR_API_KEY
```

### Build standalone `.exe`

Run the build script to publish a self-contained single-file Windows executable directly into `tools\FundMarket.Desktop.exe`:

```cmd
tools\build-exe.cmd
```

You can optionally pass a build configuration and runtime identifier (defaults: `Release` and `win-x64`):

```cmd
tools\build-exe.cmd Release win-x64
```
