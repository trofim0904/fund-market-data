namespace FundMarket.Desktop;

public static class Constants
{
    public const string DatabaseFileName = Core.Constants.DatabaseFileName;

    public const string FinnhubApiKeyEnvVar = Core.Constants.FinnhubApiKeyEnvVar;

    public const string PriceCacheTtlSecondsEnvVar = Core.Constants.PriceCacheTtlSecondsEnvVar;

    public const int HttpClientTimeoutSeconds = 90;

    public const string LogFileName = "log";

    public const string LogsDirectoryName = "Logs";

    public const int AISettingsSingletonId = 1;

    public const string BuyAction = Core.Constants.BuyAction;

    public const string SellAction = Core.Constants.SellAction;

    public const string AllHorizonsFilter = Core.Constants.AllHorizonsFilter;

    public const string ShortTermHorizon = Core.Constants.ShortTermHorizon;

    public const string MidTermHorizon = Core.Constants.MidTermHorizon;

    public const string LongTermHorizon = Core.Constants.LongTermHorizon;

    public const decimal MinRiskTolerancePercent = Core.Constants.MinRiskTolerancePercent;

    public const decimal MaxRiskTolerancePercent = Core.Constants.MaxRiskTolerancePercent;

    public const string CsvFileFilter = "CSV files (*.csv)|*.csv";

    public const string TickersCsvFilePrefix = "tickers-";

    public const string TickersCsvDateFormat = "yyyyMMdd-HHmmss";

    public const string CsvFileExtension = ".csv";
}
