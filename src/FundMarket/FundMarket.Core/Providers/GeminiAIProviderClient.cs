using System.Text;
using System.Text.Json;
using FundMarket.Core.Models;

namespace FundMarket.Core.Providers;

public class GeminiAIProviderClient(HttpClient httpClient) : AIProviderClientBase(httpClient)
{
    public override string ProviderName => AIProviderNames.Gemini;

    public override IReadOnlyList<string> SupportedModels { get; } =
    [
        "gemini-2.5-flash",
        "gemini-2.5-pro",
        "gemini-2.0-flash"
    ];

    public override async Task<string> GetRecommendationsAsync(AIRecommendationSettings settings, string payloadJson)
    {
        var requestBody = JsonSerializer.Serialize(new
        {
            system_instruction = new
            {
                parts = new[] { new { text = BuildCombinedSystemPrompt() } }
            },
            contents = new[]
            {
                new
                {
                    role = "user",
                    parts = new[] { new { text = BuildUserPrompt(payloadJson) } }
                }
            },
            generationConfig = new
            {
                temperature = Constants.Temperature,
                responseMimeType = Constants.JsonMediaType
            }
        });
        var endpoint = BuildEndpoint(settings.Model);
        var responseText = await SendJsonRequestAsync(() => CreateRequest(endpoint, settings.ApiKey, requestBody));
        return ExtractAssistantMessage(responseText);
    }

    public override async Task TestConnectionAsync(AIRecommendationSettings settings)
    {
        var requestBody = JsonSerializer.Serialize(new
        {
            system_instruction = new
            {
                parts = new[] { new { text = Constants.HealthCheckSystemPrompt } }
            },
            contents = new[]
            {
                new
                {
                    role = "user",
                    parts = new[] { new { text = Constants.HealthCheckPrompt } }
                }
            },
            generationConfig = new
            {
                temperature = Constants.Temperature,
                responseMimeType = Constants.JsonMediaType,
                maxOutputTokens = Constants.GeminiTestMaxOutputTokens
            }
        });
        var endpoint = BuildEndpoint(settings.Model);
        await SendJsonRequestAsync(() => CreateRequest(endpoint, settings.ApiKey, requestBody));
    }

    private static string BuildEndpoint(string model)
    {
        var normalizedModel = model.Trim();
        if (normalizedModel.StartsWith(Constants.GeminiModelsPrefix, StringComparison.OrdinalIgnoreCase))
        {
            normalizedModel = normalizedModel[Constants.GeminiModelsPrefix.Length..];
        }
        return $"{Constants.GeminiModelsBaseEndpoint}/{Uri.EscapeDataString(normalizedModel)}:generateContent";
    }

    private static HttpRequestMessage CreateRequest(string endpoint, string apiKey, string requestBody)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, endpoint)
        {
            Content = new StringContent(requestBody, Encoding.UTF8, Constants.JsonMediaType)
        };
        request.Headers.TryAddWithoutValidation(Constants.GeminiApiKeyHeader, apiKey);
        return request;
    }

    private static string ExtractAssistantMessage(string responseText)
    {
        using var document = JsonDocument.Parse(responseText);
        var root = document.RootElement;
        if (root.TryGetProperty("candidates", out var candidates) &&
            candidates.ValueKind == JsonValueKind.Array &&
            candidates.GetArrayLength() > 0)
        {
            var firstCandidate = candidates[0];
            if (firstCandidate.TryGetProperty("content", out var content) &&
                content.TryGetProperty("parts", out var parts) &&
                parts.ValueKind == JsonValueKind.Array)
            {
                var sb = new StringBuilder();
                foreach (var part in parts.EnumerateArray())
                {
                    if (part.TryGetProperty("thought", out var thought) &&
                        thought.ValueKind == JsonValueKind.True)
                    {
                        continue;
                    }
                    if (part.TryGetProperty("text", out var text) &&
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
        }
        if (root.TryGetProperty("promptFeedback", out var feedback) &&
            feedback.TryGetProperty("blockReason", out var blockReason) &&
            blockReason.ValueKind == JsonValueKind.String)
        {
            throw new InvalidOperationException(Messages.GeminiRequestBlocked(blockReason.GetString()));
        }
        throw new InvalidOperationException(Messages.GeminiNoCandidateContent);
    }
}
