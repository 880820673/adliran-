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

    public Task<AiCompletionResult?> CompleteAsync(
        IReadOnlyList<AiChatMessage> messages,
        CancellationToken cancellationToken = default) =>
        SendAsync(messages, [], _maxTokens, cancellationToken);

    public Task<AiCompletionResult?> CompleteWithAttachmentsAsync(
        IReadOnlyList<AiChatMessage> messages,
        IReadOnlyList<AiAttachment> attachments,
        int maxTokens,
        CancellationToken cancellationToken = default) =>
        SendAsync(messages, attachments, maxTokens > 0 ? maxTokens : _maxTokens, cancellationToken);

    private async Task<AiCompletionResult?> SendAsync(
        IReadOnlyList<AiChatMessage> messages,
        IReadOnlyList<AiAttachment> attachments,
        int maxTokens,
        CancellationToken cancellationToken)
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

            var lastUserIndex = -1;
            for (var i = messages.Count - 1; i >= 0; i--)
            {
                if (string.Equals(messages[i].Role, "user", StringComparison.OrdinalIgnoreCase))
                {
                    lastUserIndex = i;
                    break;
                }
            }

            var payloadMessages = messages.Select((message, index) => new
            {
                role = message.Role,
                content = BuildContent(message, index == lastUserIndex && attachments.Count > 0, attachments)
            }).ToArray();

            request.Content = JsonContent.Create(new
            {
                model = _model,
                max_tokens = maxTokens,
                messages = payloadMessages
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

            var text = content.ValueKind == JsonValueKind.String ? content.GetString()?.Trim() : null;
            if (string.IsNullOrWhiteSpace(text))
            {
                return null;
            }

            AiTokenUsage? usage = null;
            if (document.RootElement.TryGetProperty("usage", out var usageElement)
                && usageElement.ValueKind == JsonValueKind.Object)
            {
                var prompt = ReadTokenCount(usageElement, "prompt_tokens", "input_tokens");
                var completion = ReadTokenCount(usageElement, "completion_tokens", "output_tokens");
                var total = ReadTokenCount(usageElement, "total_tokens");
                if (total <= 0)
                {
                    total = prompt + completion;
                }

                if (prompt > 0 || completion > 0 || total > 0)
                {
                    usage = new AiTokenUsage(prompt, completion, total);
                }
            }

            return new AiCompletionResult(text, usage, _model);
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

    private static int ReadTokenCount(JsonElement element, params string[] names)
    {
        foreach (var name in names)
        {
            if (element.TryGetProperty(name, out var value) && value.TryGetInt32(out var number) && number > 0)
            {
                return number;
            }
        }

        return 0;
    }

    private static object BuildContent(
        AiChatMessage message,
        bool withAttachments,
        IReadOnlyList<AiAttachment> attachments)
    {
        if (!withAttachments)
        {
            return message.Content;
        }

        var parts = new List<object>
        {
            new Dictionary<string, object?> { ["type"] = "text", ["text"] = message.Content }
        };

        foreach (var attachment in attachments)
        {
            var extension = Path.GetExtension(attachment.FileName).ToLowerInvariant();
            var contentType = ResolveContentType(attachment.ContentType, extension);
            var base64 = Convert.ToBase64String(attachment.Content);

            if (contentType.StartsWith("image/", StringComparison.OrdinalIgnoreCase))
            {
                parts.Add(new Dictionary<string, object?>
                {
                    ["type"] = "image_url",
                    ["image_url"] = new Dictionary<string, object?> { ["url"] = $"data:{contentType};base64,{base64}" }
                });
            }
            else if (contentType == "application/pdf" || extension == ".pdf")
            {
                parts.Add(new Dictionary<string, object?>
                {
                    ["type"] = "file",
                    ["file"] = new Dictionary<string, object?>
                    {
                        ["filename"] = attachment.FileName,
                        ["file_data"] = $"data:application/pdf;base64,{base64}"
                    }
                });
            }
            else
            {
                parts.Add(new Dictionary<string, object?>
                {
                    ["type"] = "text",
                    ["text"] = $"[فایل پیوست: {attachment.FileName}]"
                });
            }
        }

        return parts;
    }

    private static string ResolveContentType(string? contentType, string extension)
    {
        if (!string.IsNullOrWhiteSpace(contentType) &&
            !string.Equals(contentType, "application/octet-stream", StringComparison.OrdinalIgnoreCase))
        {
            return contentType;
        }

        return extension switch
        {
            ".png" => "image/png",
            ".jpg" or ".jpeg" => "image/jpeg",
            ".pdf" => "application/pdf",
            _ => "application/octet-stream"
        };
    }
}