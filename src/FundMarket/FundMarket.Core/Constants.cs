namespace FundMarket.Core;

public static class Constants
{
    public const string BuyAction = "Buy";

    public const string SellAction = "Sell";

    public const string AllHorizonsFilter = "All";

    public const string ShortTermHorizon = "Short";

    public const string MidTermHorizon = "Mid";

    public const string LongTermHorizon = "Long";

    public const string DefaultAIModel = "gpt-4o-mini";

    public const decimal DefaultRiskTolerancePercent = 10m;

    public const decimal MinRiskTolerancePercent = 0m;

    public const decimal MaxRiskTolerancePercent = 100m;

    public const int MaxRetryAttempts = 5;

    public const int InitialRetryDelaySeconds = 2;

    public const int MaxRetryDelaySeconds = 30;

    public const decimal Temperature = 0.2m;

    public const string ResponseFormatType = "json_object";

    public const string JsonMediaType = "application/json";

    public const string BearerScheme = "Bearer";

    public const string OpenAIChatCompletionsEndpoint = "https://api.openai.com/v1/chat/completions";

    public const int OpenAIReasoningTestMaxTokens = 128;

    public const int OpenAITestMaxTokens = 32;

    public const string GeminiModelsBaseEndpoint = "https://generativelanguage.googleapis.com/v1beta/models";

    public const string GeminiApiKeyHeader = "x-goog-api-key";

    public const string GeminiModelsPrefix = "models/";

    public const int GeminiTestMaxOutputTokens = 256;

    public const string AnthropicMessagesEndpoint = "https://api.anthropic.com/v1/messages";

    public const string AnthropicApiKeyHeader = "x-api-key";

    public const string AnthropicVersionHeader = "anthropic-version";

    public const string AnthropicApiVersion = "2023-06-01";

    public const int AnthropicMaxTokens = 4096;

    public const int AnthropicTestMaxTokens = 32;

    public const int AnthropicOverloadedStatusCode = 529;

    public const int MaxErrorBodyLength = 500;

    public const string HealthCheckPrompt = "health-check";

    public const string HealthCheckSystemPrompt = "Return JSON only: {\"ok\":true}";

    public const string NotAvailable = "n/a";

    public const string DatabaseFileName = "StockMarket.db";

    public const string FinnhubApiKeyEnvVar = "FinnhubStockApiKey";

    public const string PriceCacheTtlSecondsEnvVar = "FinnhubPriceCacheTtlSeconds";

    public const int DefaultPriceCacheTtlSeconds = 180;
}
