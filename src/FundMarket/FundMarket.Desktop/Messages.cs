namespace FundMarket.Desktop;

public static class Messages
{
    public const string ApplicationErrorTitle = "Application Error";

    public const string RateLimitReachedTitle = "Rate Limit Reached";

    public const string GenericErrorOccurredLog = "An error occurred.";

    public const string GenericErrorMessage = "Something went wrong while processing the request.";

    public const string OrderCompletedStatus = "Completed";

    public const string SelectAssetRequired = "Please select an asset.";

    public const string QuantityMustBePositive = "Quantity must be greater than zero.";

    public const string PriceCannotBeNegative = "Price cannot be negative.";

    public const string AISettingsLoaded = "AI settings loaded.";

    public const string AISettingsLoadFailed = "Failed to load AI settings.";

    public const string AISettingsLoadFailedLog = "Failed to load AI settings from the database.";

    public const string SavingAISettings = "Saving AI settings...";

    public const string AISettingsSaved = "AI settings saved.";

    public const string AISettingsSaveFailed = "Failed to save AI settings.";

    public const string AISettingsSaveFailedLog = "Failed to save AI settings to the database.";

    public const string TestingModelConnection = "Testing model connection...";

    public const string ModelConnectionFailed = "Model connection failed.";

    public const string SelectAIProviderRequired = "Please select an AI provider.";

    public const string SelectOrEnterAIModelRequired = "Please select or enter an AI model.";

    public const string ApiKeyRequiredForTest = "Please enter an API key before testing the connection.";

    public const string RiskToleranceOutOfRange = Core.Messages.RiskToleranceOutOfRange;

    public const string AmountToInvestNegative = Core.Messages.AmountToInvestNegative;

    public const string GeneratingAIRecommendations = "Generating AI recommendations...";

    public const string GeneratingPortfolioRecommendations = "Generating portfolio recommendations...";

    public const string NoRecommendationsGenerated = "No recommendations generated for the current amount.";

    public const string AIRateLimitFallbackLog = "AI request was rate limited. Falling back to default recommendation service.";

    public const string AIRateLimitFallingBack = "AI rate limit reached. Falling back to default recommendations...";

    public const string AIRateLimitFallbackDialogMessage = "AI provider rate limit was reached. Default recommendations were generated instead.";

    public const string RecommendationsFailed = "Failed to generate recommendations.";

    public const string AddToBuyLabel = "+ Buy";

    public const string AddToSellLabel = "+ Sell";

    public const string OrderAddedBadge = "✓ Added";

    public const string ConfirmBuyOrderTitle = "Confirm Buy Order";

    public const string ConfirmSellOrderTitle = "Confirm Sell Order";

    public const string CannotSellUnaddedTicker = "This ticker is not in your Tickers list and cannot be sold.";

    public const string AddTickerBeforeBuyRequired = "Enable 'Add ticker to Tickers' to record a Buy order for a new symbol.";

    public static string ConnectedToProvider(string provider, string model) =>
        $"Connected to {provider} ({model}).";

    public static string GeneratedRecommendations(int count) =>
        $"Generated {count} recommendation(s).";

    public static string AIRateLimitFallbackGenerated(int count) =>
        $"AI rate limit reached. Generated {count} default recommendation(s).";

    public static string AddedOrderSummary(string action, decimal qty, string ticker, decimal price) =>
        $"{action}: {qty:0.####} {ticker} @ {price:N2}";

    public static string RecommendationOrderAdded(string action, decimal qty, string ticker, decimal price) =>
        $"Recorded {action} order: {qty:0.####} {ticker} @ {price:N2}.";

    public static string RecommendationOrderAddedWithTicker(string action, decimal qty, string ticker, decimal price) =>
        $"Added ticker {ticker} and recorded {action} order: {qty:0.####} {ticker} @ {price:N2}.";

    public static string AddTickerPrompt(string ticker) =>
        $"Add '{ticker}' to Tickers before saving this Buy order";
}
