using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using AdlIran.Application.Abstractions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace AdlIran.Infrastructure.Ai;

/// <summary>
/// کلاینت سرویس‌های سازگار با OpenAI (مثل noqte.ai) برای پاسخ‌گویی دستیار حقوقی.
/// </summary>
public class OpenAiCompatibleChatClient(
    IHttpClientFactory httpClientFactory,
    IConfiguration configuration,
    ILogger<OpenAiCompatibleChatClient> logger) : IAiChatClient
{
    private readonly string _apiKey = configuration["Ai:ApiKey"] ?? string.Empty;
    private readonly string _baseUrl = (configuration["Ai:BaseUrl"] ?? "https://api.noqte.ai/v1").TrimEnd('/');
    private readonly string _model = string.IsNullOrWhiteSpace(configuration["Ai:Model"])
        ? "claude-sonnet-5.6"
        : configuration["Ai:Model"]!.Trim();
    private readonly int _maxTokens = int.TryParse(configuration["Ai:MaxTokens"], out var max) && max > 0 ? max : 900;

    public bool IsEnabled => !string.IsNullOrWhiteSpace(_apiKey);

    public async Task<string?> CompleteAsync(
        IReadOnlyList<AiChatMessage> messages,
        CancellationToken cancellationToken = default)
    {
        if (!IsEnabled || messages.Count == 0)
        {
            return null;
        }

        try
        {
            var client = httpClientFactory.CreateClient("ai");
            using var request = new HttpRequestMessage(HttpMethod.Post, $"{_baseUrl}/chat/completions");
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _apiKey);
            request.Content = JsonContent.Create(new
            {
                model = _model,
                max_tokens = _maxTokens,
                messages = messages.Select(m => new { role = m.Role, content = m.Content }).ToArray()
            });

            using var response = await client.SendAsync(request, cancellationToken);
            var body = await response.Content.ReadAsStringAsync(cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                logger.LogWarning(
                    "AI chat request failed with HTTP {Status}: {Body}",
                    (int)response.StatusCode,
                    body.Length > 300 ? body[..300] : body);
                return null;
            }

            using var document = JsonDocument.Parse(body);
            if (!document.RootElement.TryGetProperty("choices", out var choices)
                || choices.ValueKind != JsonValueKind.Array
                || choices.GetArrayLength() == 0
                || choices[0].ValueKind != JsonValueKind.Object
                || !choices[0].TryGetProperty("message", out var message)
                || !message.TryGetProperty("content", out var content))
            {
                return null;
            }

            var text = content.GetString()?.Trim();
            return string.IsNullOrWhiteSpace(text) ? null : text;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            logger.LogWarning(exception, "AI chat request threw an exception.");
            return null;
        }
    }
}
