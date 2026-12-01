using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using FundMarket.Core.Models;

namespace FundMarket.Core.Providers;

public class OpenAIProviderClient(HttpClient httpClient) : AIProviderClientBase(httpClient)
{
    public override string ProviderName => AIProviderNames.OpenAI;

    public override IReadOnlyList<string> SupportedModels { get; } =
    [
        "gpt-4.1-mini",
        "gpt-4o-mini",
        "gpt-4.1",
        "o4-mini"
    ];

    public override async Task<string> GetRecommendationsAsync(AIRecommendationSettings settings, string payloadJson)
    {
        var messages = new[]
        {
            new { role = "system", content = Messages.AISystemPrompt },
            new { role = "system", content = Messages.AIResponseContract },
            new { role = "user", content = BuildUserPrompt(payloadJson) }
        };
        var payload = new Dictionary<string, object>
        {
            ["model"] = settings.Model,
            ["response_format"] = new { type = Constants.ResponseFormatType },
            ["messages"] = messages
        };
        if (!IsReasoningModel(settings.Model))
        {
            payload["temperature"] = Constants.Temperature;
        }
        var requestBody = JsonSerializer.Serialize(payload);
        var responseText = await SendJsonRequestAsync(() => CreateRequest(settings.ApiKey, requestBody));
        return ExtractAssistantMessage(responseText);
    }

    public override async Task TestConnectionAsync(AIRecommendationSettings settings)
    {
        var messages = new[]
        {
            new { role = "system", content = Constants.HealthCheckSystemPrompt },
            new { role = "user", content = Constants.HealthCheckPrompt }
        };
        var payload = new Dictionary<string, object>
        {
            ["model"] = settings.Model,
            ["response_format"] = new { type = Constants.ResponseFormatType },
            ["messages"] = messages
        };
        if (IsReasoningModel(settings.Model))
        {
            payload["max_completion_tokens"] = Constants.OpenAIReasoningTestMaxTokens;
        }
        else
        {
            payload["temperature"] = Constants.Temperature;
            payload["max_tokens"] = Constants.OpenAITestMaxTokens;
        }
        var requestBody = JsonSerializer.Serialize(payload);
        await SendJsonRequestAsync(() => CreateRequest(settings.ApiKey, requestBody));
    }

    private static HttpRequestMessage CreateRequest(string apiKey, string requestBody)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, Constants.OpenAIChatCompletionsEndpoint)
        {
            Content = new StringContent(requestBody, Encoding.UTF8, Constants.JsonMediaType)
        };
        request.Headers.Authorization = new AuthenticationHeaderValue(Constants.BearerScheme, apiKey);
        return request;
    }

    private static bool IsReasoningModel(string model)
    {
        return model.StartsWith("o1", StringComparison.OrdinalIgnoreCase)
               || model.StartsWith("o3", StringComparison.OrdinalIgnoreCase)
               || model.StartsWith("o4", StringComparison.OrdinalIgnoreCase)
               || model.StartsWith("gpt-5", StringComparison.OrdinalIgnoreCase);
    }

    private static string ExtractAssistantMessage(string responseText)
    {
        try
        {
            using var document = JsonDocument.Parse(responseText);
            if (document.RootElement.TryGetProperty("choices", out var choices) &&
                choices.ValueKind == JsonValueKind.Array &&
                choices.GetArrayLength() > 0)
            {
                var firstChoice = choices[0];
                if (firstChoice.TryGetProperty("message", out var message) &&
                    message.TryGetProperty("content", out var content))
                {
                    if (content.ValueKind == JsonValueKind.String)
                    {
                        return content.GetString() ?? string.Empty;
                    }
                    if (content.ValueKind == JsonValueKind.Array)
                    {
                        var sb = new StringBuilder();
                        foreach (var part in content.EnumerateArray())
                        {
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
            }
        }
        catch (JsonException)
        {
            // Fall back to the raw response text.
        }
        return responseText;
    }
}
