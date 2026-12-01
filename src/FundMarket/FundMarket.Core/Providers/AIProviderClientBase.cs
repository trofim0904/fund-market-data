using System.Net;
using System.Text.Json;
using FundMarket.Core.Models;

namespace FundMarket.Core.Providers;

public abstract class AIProviderClientBase(HttpClient httpClient) : IAIProviderClient
{
    public abstract string ProviderName { get; }

    public abstract IReadOnlyList<string> SupportedModels { get; }

    public abstract Task<string> GetRecommendationsAsync(AIRecommendationSettings settings, string payloadJson);

    public abstract Task TestConnectionAsync(AIRecommendationSettings settings);

    protected static string BuildUserPrompt(string payloadJson)
    {
        return Messages.AIUserPrompt(payloadJson);
    }

    protected static string BuildCombinedSystemPrompt()
    {
        return Messages.AICombinedSystemPrompt();
    }

    protected async Task<string> SendJsonRequestAsync(Func<HttpRequestMessage> requestFactory)
    {
        using var response = await SendWithRetryAsync(requestFactory);
        var responseText = await response.Content.ReadAsStringAsync();
        if (!response.IsSuccessStatusCode)
        {
            var providerError = ExtractErrorMessage(responseText);
            var statusCode = (int)response.StatusCode;
            var message = string.IsNullOrWhiteSpace(providerError)
                ? Messages.AIRequestFailed(ProviderName, statusCode, response.ReasonPhrase)
                : Messages.AIProviderError(ProviderName, statusCode, providerError);
            throw new HttpRequestException(message, null, response.StatusCode);
        }
        return responseText;
    }

    private async Task<HttpResponseMessage> SendWithRetryAsync(Func<HttpRequestMessage> requestFactory)
    {
        for (var attempt = 1; attempt <= Constants.MaxRetryAttempts; attempt++)
        {
            using var request = requestFactory();
            var response = await httpClient.SendAsync(request);
            if (response.IsSuccessStatusCode || !IsRetryableStatusCode(response.StatusCode))
            {
                return response;
            }
            if (attempt == Constants.MaxRetryAttempts)
            {
                var errorBody = await response.Content.ReadAsStringAsync();
                var providerError = ExtractErrorMessage(errorBody);
                var statusCode = response.StatusCode;
                var retryAfter = response.Headers.RetryAfter?.ToString() ?? Constants.NotAvailable;
                response.Dispose();
                var detail = string.IsNullOrWhiteSpace(providerError)
                    ? Truncate(errorBody, Constants.MaxErrorBodyLength)
                    : providerError;
                if (statusCode == HttpStatusCode.TooManyRequests)
                {
                    throw new HttpRequestException(
                        Messages.AIRateLimitExceeded(ProviderName, retryAfter, detail),
                        null,
                        HttpStatusCode.TooManyRequests);
                }
                throw new HttpRequestException(
                    Messages.AIServiceUnavailable(ProviderName, (int)statusCode, detail),
                    null,
                    statusCode);
            }
            var delay = GetRetryDelay(response, attempt);
            response.Dispose();
            await Task.Delay(delay);
        }
        throw new HttpRequestException(Messages.AIRequestFailedAfterRetries(ProviderName));
    }

    private static bool IsRetryableStatusCode(HttpStatusCode statusCode)
    {
        var code = (int)statusCode;
        return statusCode == HttpStatusCode.TooManyRequests
               || statusCode == HttpStatusCode.ServiceUnavailable
               || code == Constants.AnthropicOverloadedStatusCode;
    }

    private static TimeSpan GetRetryDelay(HttpResponseMessage response, int attempt)
    {
        var retryAfter = response.Headers.RetryAfter;
        if (retryAfter?.Delta is { } delta && delta > TimeSpan.Zero)
        {
            return TimeSpan.FromSeconds(Math.Min(delta.TotalSeconds, Constants.MaxRetryDelaySeconds));
        }
        if (retryAfter?.Date is { } date)
        {
            var dateDelay = date - DateTimeOffset.UtcNow;
            if (dateDelay > TimeSpan.Zero)
            {
                return TimeSpan.FromSeconds(Math.Min(dateDelay.TotalSeconds, Constants.MaxRetryDelaySeconds));
            }
        }
        var exponentialSeconds = Math.Min(
            Constants.InitialRetryDelaySeconds * Math.Pow(2, attempt - 1),
            Constants.MaxRetryDelaySeconds);
        var jitterSeconds = Random.Shared.NextDouble();
        return TimeSpan.FromSeconds(exponentialSeconds + jitterSeconds);
    }

    private static string ExtractErrorMessage(string responseBody)
    {
        if (string.IsNullOrWhiteSpace(responseBody))
        {
            return string.Empty;
        }
        try
        {
            using var document = JsonDocument.Parse(responseBody);
            var root = document.RootElement;
            if (root.ValueKind == JsonValueKind.Object)
            {
                if (root.TryGetProperty("error", out var errorElement))
                {
                    if (errorElement.ValueKind == JsonValueKind.Object &&
                        errorElement.TryGetProperty("message", out var messageElement) &&
                        messageElement.ValueKind == JsonValueKind.String)
                    {
                        return Truncate(messageElement.GetString() ?? string.Empty, Constants.MaxErrorBodyLength);
                    }
                    if (errorElement.ValueKind == JsonValueKind.String)
                    {
                        return Truncate(errorElement.GetString() ?? string.Empty, Constants.MaxErrorBodyLength);
                    }
                }
                if (root.TryGetProperty("message", out var rootMessage) &&
                    rootMessage.ValueKind == JsonValueKind.String)
                {
                    return Truncate(rootMessage.GetString() ?? string.Empty, Constants.MaxErrorBodyLength);
                }
            }
        }
        catch (JsonException)
        {
            // Response was not JSON; fall through to raw body truncation.
        }
        return Truncate(responseBody.Trim(), Constants.MaxErrorBodyLength);
    }

    private static string Truncate(string value, int maxLength)
    {
        return value.Length <= maxLength ? value : value[..maxLength];
    }
}
