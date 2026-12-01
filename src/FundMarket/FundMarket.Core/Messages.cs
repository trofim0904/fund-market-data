namespace FundMarket.Core;

public static class Messages
{
    public const string DefaultAssetNotBoughtReason = "The asset is not yet bought.";

    public const string DefaultAIRecommendationReason = "AI recommendation.";

    public const string ExpectedInPortfolioMarker = "Expected in portfolio";

    public const string TickerNotFound = "Ticker not found.";

    public const string AmountToInvestNegative = "Amount to invest cannot be negative.";

    public const string AIProviderNotConfigured = "AI provider is not configured.";

    public const string AIModelNotConfigured = "AI model is not configured.";

    public const string AIApiKeyNotConfigured = "AI API key is not configured.";

    public const string RiskToleranceOutOfRange = "Risk tolerance must be between 0 and 100.";

    public const string AIResponseMustBeObject = "AI response must be an object with a recommendations array.";

    public const string AIResponseMustContainArray = "AI response must contain an array of recommendations.";

    public const string GeminiNoCandidateContent = "Gemini response did not contain any candidate content.";

    public const string AnthropicNoTextContent = "Anthropic response did not contain any text content.";

    public const string AIResponseContract =
        "Return valid JSON only. Use the root object {\"recommendations\": [...]} and include only the fields ticker, action, qty, reason, riskPercent, newAsset.";

    public const string AIUserPromptPrefix =
        "Use the following portfolio snapshot and recommend up to 5 actions. Return JSON only.";

    public const string AISystemPrompt = """
You are an investment assistant. Analyze the user's current portfolio, open purchases, completed sales, and active tickers.
Return JSON only in the following shape:
{
  "recommendations": [
    {
      "ticker": "AAPL",
      "action": "Buy",
      "qty": 1,
      "reason": "Short explanation",
      "riskPercent": 12.5,
      "newAsset": false
    }
  ]
}
Use action values Buy or Sell. Qty must be positive. Risk percent must be between 0 and 100.
Only recommend Sell for tickers that are currently owned in portfolio.assets, and do not exceed the currently owned quantity.
Set riskPercent per recommendation based on that ticker and action (do not return a flat identical value for all rows).
You must define strategy from riskTolerancePercent itself: lower tolerance should produce more conservative actions, smaller position changes, and fewer speculative ideas; higher tolerance can propose more aggressive moves and new assets.
Risk tolerance must influence not only riskPercent numbers but also action selection and qty sizing.
Treat target/current allocation percentages as informative context, not strict constraints.
Balance allocation with diversification, concentration risk, and practical portfolio improvements.
When a recommended ticker is not currently owned, set newAsset to true.
If there are suitable unowned tickers, include at least one Buy recommendation with newAsset=true.
Keep the result focused on the most useful recommendations for the user's portfolio.
""";

    public static string AIProviderNotRegistered(string providerName) =>
        $"AI provider '{providerName}' is not registered.";

    public static string ExpectedInPortfolio(decimal? expectedPercent) =>
        $"{ExpectedInPortfolioMarker} {expectedPercent}%";

    public static string CurrentVsExpectedPercent(decimal? currentPercent, decimal? expectedPercent) =>
        $"Current percent in portfolio is {currentPercent}%, expected {expectedPercent}%";

    public static string AIRequestFailed(string providerName, int statusCode, string? reasonPhrase) =>
        $"{providerName} API request failed with HTTP {statusCode} ({reasonPhrase}).";

    public static string AIProviderError(string providerName, int statusCode, string providerError) =>
        $"{providerName} API error (HTTP {statusCode}): {providerError}";

    public static string AIRateLimitExceeded(string providerName, string retryAfter, string detail) =>
        $"{providerName} rate limit exceeded (HTTP 429). Retry-After: {retryAfter}. {detail}";

    public static string AIServiceUnavailable(string providerName, int statusCode, string detail) =>
        $"{providerName} service temporarily unavailable (HTTP {statusCode}). {detail}";

    public static string AIRequestFailedAfterRetries(string providerName) =>
        $"{providerName} request failed after retries.";

    public static string GeminiRequestBlocked(string? blockReason) =>
        $"Gemini blocked the request: {blockReason}.";

    public static string AIUserPrompt(string payloadJson) =>
        $"{AIUserPromptPrefix}\n{payloadJson}";

    public static string AICombinedSystemPrompt() =>
        $"{AISystemPrompt}\n\n{AIResponseContract}";
}
