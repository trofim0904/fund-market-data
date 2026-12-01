# Fund Market Data  
**Read & Analyze Fund Market Data**

## Overview  
`fund-market-data` is a .NET / WPF desktop application and library suite for tracking stock portfolios, recording buy/sell transactions, analyzing current valuations, and generating portfolio allocation recommendations.

---

## Solution Structure  
The solution (`src/FundMarket/FundMarket.sln`) is organized into five layered projects:

1. **`FundMarket.Desktop`**
   - WPF desktop UI using MVVM (`CommunityToolkit.Mvvm`) and dependency injection.
   - Manages Tickers, Purchases, Sales, Totals, AI Setup, and Recommendations.
2. **`FundMarket.Core`**
   - Business logic for portfolio calculations, CSV export, target-allocation recommendations, and AI-backed recommendations (OpenAI, Gemini, Anthropic).
3. **`FundMarket.Database`**
   - EF Core + SQLite (`StockMarket.db`) data access layer with Unit of Work, Repository pattern, and automatic schema initialization.
4. **`FundMarket.Reader`**
   - External market quote reader (`FinnhubStockReader`) backed by the Finnhub API.
5. **`FundMarket.ConsoleApp`**
   - Lightweight console harness for local testing and debugging.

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
- Recommendation columns for **New**, **Action** (`Buy`/`Sell`), **Name**, **Qty**, **Risk %**, and **Reason**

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
