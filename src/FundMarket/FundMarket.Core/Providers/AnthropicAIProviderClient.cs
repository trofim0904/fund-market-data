using System.Text;
using System.Text.Json;
using FundMarket.Core.Models;

namespace FundMarket.Core.Providers;

public class AnthropicAIProviderClient(HttpClient httpClient) : AIProviderClientBase(httpClient)
{
    public override string ProviderName => AIProviderNames.Anthropic;

    public override IReadOnlyList<string> SupportedModels { get; } =
    [
        "claude-sonnet-4-6",
        "claude-haiku-4-5",
        "claude-opus-4-6"
    ];

    public override async Task<string> GetRecommendationsAsync(AIRecommendationSettings settings, string payloadJson)
    {
        var requestBody = JsonSerializer.Serialize(new
        {
            model = settings.Model,
            max_tokens = Constants.AnthropicMaxTokens,
            temperature = Constants.Temperature,
            system = BuildCombinedSystemPrompt(),
            messages = new[]
            {
                new { role = "user", content = BuildUserPrompt(payloadJson) }
            }
        });
        var responseText = await SendJsonRequestAsync(() => CreateRequest(settings.ApiKey, requestBody));
        return ExtractAssistantMessage(responseText);
    }

    public override async Task TestConnectionAsync(AIRecommendationSettings settings)
    {
        var requestBody = JsonSerializer.Serialize(new
        {
            model = settings.Model,
            max_tokens = Constants.AnthropicTestMaxTokens,
            temperature = Constants.Temperature,
            system = Constants.HealthCheckSystemPrompt,
            messages = new[]
            {
                new { role = "user", content = Constants.HealthCheckPrompt }
            }
        });
        await SendJsonRequestAsync(() => CreateRequest(settings.ApiKey, requestBody));
    }

    private static HttpRequestMessage CreateRequest(string apiKey, string requestBody)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, Constants.AnthropicMessagesEndpoint)
        {
            Content = new StringContent(requestBody, Encoding.UTF8, Constants.JsonMediaType)
        };
        request.Headers.TryAddWithoutValidation(Constants.AnthropicApiKeyHeader, apiKey);
        request.Headers.TryAddWithoutValidation(Constants.AnthropicVersionHeader, Constants.AnthropicApiVersion);
        return request;
    }

    private static string ExtractAssistantMessage(string responseText)
    {
        using var document = JsonDocument.Parse(responseText);
        var root = document.RootElement;
        if (root.TryGetProperty("content", out var content) &&
            content.ValueKind == JsonValueKind.Array)
        {
            var sb = new StringBuilder();
            foreach (var block in content.EnumerateArray())
            {
                if (block.TryGetProperty("type", out var type) &&
                    type.ValueKind == JsonValueKind.String &&
                    string.Equals(type.GetString(), "text", StringComparison.OrdinalIgnoreCase) &&
                    block.TryGetProperty("text", out var text) &&
                    text.ValueKind == JsonValueKind.String)
                {
                    sb.Append(text.GetString());
                }
            }
            if (sb.Length > 0)
            {
                return sb.ToString();
            }
        }
        throw new InvalidOperationException(Messages.AnthropicNoTextContent);
    }
}
