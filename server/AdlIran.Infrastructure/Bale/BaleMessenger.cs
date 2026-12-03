using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json;
using AdlIran.Application.Abstractions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace AdlIran.Infrastructure.Bale;

public class BaleMessenger(
    IHttpClientFactory httpClientFactory,
    IConfiguration configuration,
    ILogger<BaleMessenger> logger) : IBaleMessenger
{
    private readonly string? _token = configuration["Bale:Token"];
    private readonly string _apiBase = (configuration["Bale:ApiBase"] ?? "https://tapi.bale.ai").TrimEnd('/');

    public bool IsEnabled => !string.IsNullOrWhiteSpace(_token);

    public bool AllowDemoCodes =>
        !bool.TryParse(configuration["Bale:AllowDemoCodes"], out var allow) || allow;

    public string? BotUsername
    {
        get
        {
            var value = configuration["Bale:BotUsername"]?.Trim();
            return string.IsNullOrWhiteSpace(value) ? null : value.TrimStart('@');
        }
    }

    public async Task<bool> SendMessageAsync(
        string chatId,
        string text,
        CancellationToken cancellationToken = default,
        string? replyMarkupJson = null)
    {
        if (!IsEnabled || string.IsNullOrWhiteSpace(chatId) || string.IsNullOrWhiteSpace(text))
        {
            return false;
        }

        try
        {
            var client = httpClientFactory.CreateClient("bale");
            var url = $"{_apiBase}/bot{_token}/sendMessage";

            var payload = new Dictionary<string, object?>
            {
                ["chat_id"] = chatId,
                ["text"] = text
            };

            if (!string.IsNullOrWhiteSpace(replyMarkupJson))
            {
                using var markup = JsonDocument.Parse(replyMarkupJson);
                payload["reply_markup"] = markup.RootElement.Clone();
            }

            using var response = await client.PostAsJsonAsync(url, payload, cancellationToken);

            var body = await response.Content.ReadAsStringAsync(cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                logger.LogWarning("Bale sendMessage failed with HTTP {Status}: {Body}", (int)response.StatusCode, body);
                return false;
            }

            using var document = JsonDocument.Parse(body);
            var ok = document.RootElement.TryGetProperty("ok", out var okProperty)
                     && okProperty.ValueKind == JsonValueKind.True;

            if (!ok)
            {
                var description = document.RootElement.TryGetProperty("description", out var descriptionProperty)
                    ? descriptionProperty.GetString()
                    : body;
                logger.LogWarning("Bale sendMessage rejected: {Description}", description);
            }

            return ok;
        }
        catch (Exception exception)
        {
            logger.LogWarning(exception, "Bale sendMessage threw an exception.");
            return false;
        }
    }

    public Task<bool> SendContactRequestAsync(string chatId, string text, CancellationToken cancellationToken = default)
    {
        const string markup =
            "{\"keyboard\":[[{\"text\":\"ارسال شمارهٔ من\",\"request_contact\":true}]],\"resize_keyboard\":true,\"one_time_keyboard\":true}";

        return SendMessageAsync(chatId, text, cancellationToken, markup);
    }
}
